using Itmas3.Application.Common.Exceptions;
using Itmas3.Application.Contacts.Abstractions;
using Itmas3.Domain.Contacts;

namespace Itmas3.Application.Contacts.Customers;

public sealed record RenameCustomerCommand(Guid CustomerId, int ExpectedRevision, string? Name);

/// <summary>Use case: create a customer (SPEC-0013 RF-14). A repeated one (RN-3) is a conflict (CA-8).</summary>
public sealed class CreateCustomerHandler(ICustomerRepository customers, IContactsUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    public Task<Customer> HandleAsync(string? name, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteAsync(async (audit, ct) =>
        {
            var customer = Customer.Create(name, timeProvider.GetUtcNow());
            await CustomerRules.EnsureNameAvailableAsync(customers, customer.NameKey, null, ct);

            customers.Add(customer);
            audit.Record(ContactAuditActions.CustomerCreated, ContactAuditActions.CustomerResourceType, customer.Id.ToString(), null, ContactAuditViews.Of(customer));
            return customer;
        }, cancellationToken);
}

/// <summary>
/// Use case: rename a customer. The name of another customer is a conflict: merging them is a separate, explicit operation
/// (SPEC-0013 RF-14b, <see cref="MergeCustomersHandler"/>).
/// </summary>
public sealed class RenameCustomerHandler(ICustomerRepository customers, IContactsUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    public Task<Customer> HandleAsync(RenameCustomerCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return unitOfWork.ExecuteAsync(async (audit, ct) =>
        {
            var customer = await CustomerRules.GetAsync(customers, command.CustomerId, command.ExpectedRevision, ct);
            await CustomerRules.EnsureNameAvailableAsync(customers, TextKeys.Customer(Customer.ValidName(command.Name)), customer.Id, ct);

            var before = ContactAuditViews.Of(customer);
            if (customer.Rename(command.Name, timeProvider.GetUtcNow()))
            {
                audit.Record(ContactAuditActions.CustomerUpdated, ContactAuditActions.CustomerResourceType, customer.Id.ToString(), before, ContactAuditViews.Of(customer));
            }

            return customer;
        }, cancellationToken);
    }
}

/// <summary>Use case: delete a customer without contacts (SPEC-0013 RN-13, CA-12).</summary>
public sealed class DeleteCustomerHandler(ICustomerRepository customers, IContactsUnitOfWork unitOfWork)
{
    public Task HandleAsync(Guid customerId, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteAsync(async (audit, ct) =>
        {
            var customer = await customers.GetAsync(customerId, ct) ?? throw new NotFoundException($"Customer {customerId} does not exist.");
            var contacts = await customers.CountContactsAsync(customer.Id, ct);
            if (contacts > 0)
            {
                throw new ConflictException(contacts == 1
                    ? "El cliente tiene 1 contacto. Elimínalo o pásalo a otro cliente antes."
                    : $"El cliente tiene {contacts} contactos. Elimínalos o pásalos a otro cliente antes.");
            }

            customers.Remove(customer);
            audit.Record(ContactAuditActions.CustomerDeleted, ContactAuditActions.CustomerResourceType, customer.Id.ToString(), ContactAuditViews.Of(customer), null);
            return true;
        }, cancellationToken);
}

internal static class CustomerRules
{
    public const string UnknownCustomer = "El cliente indicado no existe.";

    /// <summary>The customer to change: it must exist (404) and be the version the person saw (412).</summary>
    public static async Task<Customer> GetAsync(ICustomerRepository customers, Guid id, int expectedRevision, CancellationToken cancellationToken)
    {
        var customer = await customers.GetAsync(id, cancellationToken) ?? throw new NotFoundException($"Customer {id} does not exist.");
        return customer.Revision == expectedRevision
            ? customer
            : throw new PreconditionFailedException("Otra persona modificó este cliente. Recarga los datos e inténtalo de nuevo.");
    }

    public static async Task EnsureNameAvailableAsync(ICustomerRepository customers, string nameKey, Guid? excludeId, CancellationToken cancellationToken)
    {
        var found = await customers.FindByKeysAsync([nameKey], cancellationToken);
        if (found.TryGetValue(nameKey, out var existing) && existing.Id != excludeId)
        {
            throw new ConflictException($"Ya existe el cliente «{existing.Name}».");
        }
    }
}
