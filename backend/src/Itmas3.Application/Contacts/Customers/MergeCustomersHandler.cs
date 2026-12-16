using Itmas3.Application.Common.Exceptions;
using Itmas3.Application.Contacts.Abstractions;
using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;

namespace Itmas3.Application.Contacts.Customers;

/// <param name="SourceId">The customer whose contacts move and that is deleted.</param>
/// <param name="TargetId">The customer that stays, with its name as it is.</param>
public sealed record MergeCustomersCommand(Guid SourceId, int ExpectedRevision, Guid TargetId, bool DryRun);

/// <param name="TargetContactCount">The current count of the target on a dry run; the final one otherwise.</param>
/// <param name="ConflictingContacts">Names that both customers have; only on a dry run, because otherwise they are a conflict.</param>
public sealed record CustomerMergeResult(Customer Target, int TargetContactCount, int MovedContacts, IReadOnlyList<string> ConflictingContacts);

/// <summary>
/// Use case: merge two repeated customers (SPEC-0013 RF-14b, RN-15). Every contact of the source moves to the target and the
/// source is deleted, or nothing changes. If both have a contact with the same name, a person decides: ITMas does not choose
/// which data to keep.
/// </summary>
public sealed class MergeCustomersHandler(
    ICustomerRepository customers, IContactRepository contacts, IContactsUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    private const int MaxNamesInMessage = 10;

    public async Task<CustomerMergeResult> HandleAsync(MergeCustomersCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.DryRun)
        {
            var preview = await PlanAsync(command, cancellationToken);
            return new CustomerMergeResult(preview.Target, preview.TargetContactCount, preview.Moving.Count, preview.Conflicts);
        }

        return await unitOfWork.ExecuteAsync(async (audit, ct) =>
        {
            var plan = await PlanAsync(command, ct);
            if (plan.Conflicts.Count > 0)
            {
                throw new ConflictException(
                    $"Los dos clientes tienen estos contactos: {Enumerate(plan.Conflicts)}. Elimina o cambia el nombre de uno de cada pareja y vuelve a intentarlo.");
            }

            var now = timeProvider.GetUtcNow();
            foreach (var contact in plan.Moving)
            {
                var before = ContactAuditViews.Of(contact, plan.Source.Name);
                contact.MoveTo(plan.Target.Id, now);
                audit.Record(
                    ContactAuditActions.ContactUpdated, ContactAuditActions.ContactResourceType, contact.Id.ToString(), before, ContactAuditViews.Of(contact, plan.Target.Name));
            }

            customers.Remove(plan.Source);
            audit.Record(
                ContactAuditActions.CustomerMerged,
                ContactAuditActions.CustomerResourceType,
                plan.Source.Id.ToString(),
                ContactAuditViews.Of(plan.Source),
                new { MergedIntoId = plan.Target.Id, MergedIntoName = plan.Target.Name, MovedContacts = plan.Moving.Count });

            return new CustomerMergeResult(plan.Target, plan.TargetContactCount + plan.Moving.Count, plan.Moving.Count, []);
        }, cancellationToken);
    }

    private async Task<MergePlan> PlanAsync(MergeCustomersCommand command, CancellationToken cancellationToken)
    {
        var source = await CustomerRules.GetAsync(customers, command.SourceId, command.ExpectedRevision, cancellationToken);
        if (command.TargetId == source.Id)
        {
            throw new DomainException("Elige otro cliente: no se puede unir un cliente consigo mismo.");
        }

        var target = await customers.GetAsync(command.TargetId, cancellationToken) ?? throw new DomainException(CustomerRules.UnknownCustomer);
        var all = await contacts.ListByCustomersAsync([source.Id, target.Id], cancellationToken);
        var taken = all.Where(contact => contact.CustomerId == target.Id).Select(contact => contact.NameKey).ToHashSet(StringComparer.Ordinal);
        var moving = all.Where(contact => contact.CustomerId == source.Id).OrderBy(contact => contact.NameKey, StringComparer.Ordinal).ToList();

        return new MergePlan(source, target, taken.Count, moving, [.. moving.Where(contact => taken.Contains(contact.NameKey)).Select(contact => contact.Name)]);
    }

    private static string Enumerate(IReadOnlyList<string> names) =>
        names.Count <= MaxNamesInMessage
            ? string.Join(", ", names)
            : $"{string.Join(", ", names.Take(MaxNamesInMessage))} y {names.Count - MaxNamesInMessage} más";

    private sealed record MergePlan(Customer Source, Customer Target, int TargetContactCount, IReadOnlyList<Contact> Moving, IReadOnlyList<string> Conflicts);
}
