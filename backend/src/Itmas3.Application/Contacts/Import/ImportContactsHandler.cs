using Itmas3.Application.Contacts.Abstractions;
using Itmas3.Domain.Contacts;

namespace Itmas3.Application.Contacts.Import;

public sealed record ImportContactsCommand(Stream Content, bool DryRun);

/// <param name="ImportId">Identifies the import in the audit log; only when it was saved.</param>
public sealed record ContactImportResult(
    bool DryRun,
    Guid? ImportId,
    int New,
    int Existing,
    int Repeated,
    int Invalid,
    IReadOnlyList<string> NewCustomers,
    IReadOnlyList<string> IgnoredColumns,
    IReadOnlyList<ImportRow> Rows);

/// <summary>
/// Use case: import the contacts of an Excel file (SPEC-0013 RF-16 to RF-19). It only adds contacts and the customers they need;
/// nothing that exists changes (RN-10). The file is classified again when it is confirmed, with the data of that moment.
/// </summary>
public sealed class ImportContactsHandler(
    IContactWorkbook workbook, ICustomerRepository customers, IContactRepository contacts, IContactsUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    public async Task<ContactImportResult> HandleAsync(ImportContactsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // Read once, outside the unit of work: that one can repeat the operation.
        var content = workbook.Read(command.Content, cancellationToken);
        if (command.DryRun)
        {
            return Result(content, ContactImportClassifier.Classify(content, await SnapshotAsync(content, cancellationToken)), null);
        }

        return await unitOfWork.ExecuteAsync(async (audit, ct) =>
        {
            var snapshot = await SnapshotAsync(content, ct);
            var plan = ContactImportClassifier.Classify(content, snapshot);
            var now = timeProvider.GetUtcNow();
            var importId = Guid.CreateVersion7(now);

            var targets = snapshot.Customers.ToDictionary(StringComparer.Ordinal);
            foreach (var (key, name) in plan.NewCustomers)
            {
                var customer = Customer.Create(name, now);
                customers.Add(customer);
                targets.Add(key, customer);
                audit.Record(
                    ContactAuditActions.CustomerCreated, ContactAuditActions.CustomerResourceType, customer.Id.ToString(), null, ContactAuditViews.Of(customer, importId));
            }

            var created = new List<Contact>(plan.NewContacts.Count);
            foreach (var (customerKey, details) in plan.NewContacts)
            {
                var customer = targets[customerKey];
                var contact = Contact.Create(customer.Id, details, now);
                created.Add(contact);
                audit.Record(
                    ContactAuditActions.ContactCreated, ContactAuditActions.ContactResourceType, contact.Id.ToString(), null, ContactAuditViews.Of(contact, customer.Name, importId));
            }

            contacts.AddRange(created);

            // Only the counts: never the contents or the name of the file (§12.3).
            var result = Result(content, plan, importId);
            audit.Record(
                ContactAuditActions.ImportCompleted,
                ContactAuditActions.ImportResourceType,
                importId.ToString(),
                null,
                new { result.New, result.Existing, result.Repeated, result.Invalid, NewCustomers = result.NewCustomers.Count });
            return result;
        }, cancellationToken);
    }

    private async Task<ImportSnapshot> SnapshotAsync(WorkbookContent content, CancellationToken cancellationToken)
    {
        var (customerKeys, areaKeys) = ContactImportClassifier.KeysOf(content);
        var found = await customers.FindByKeysAsync(customerKeys, cancellationToken);
        return new ImportSnapshot(
            found,
            await contacts.ListByCustomersAsync([.. found.Values.Select(customer => customer.Id)], cancellationToken),
            await contacts.FindAreaSpellingsAsync(areaKeys, cancellationToken));
    }

    private static ContactImportResult Result(WorkbookContent content, ContactImportPlan plan, Guid? importId)
    {
        int Count(ImportRowStatus status) => plan.Rows.Count(row => row.Status == status);
        return new ContactImportResult(
            importId is null,
            importId,
            Count(ImportRowStatus.New),
            Count(ImportRowStatus.Existing),
            Count(ImportRowStatus.Repeated),
            Count(ImportRowStatus.Invalid),
            [.. plan.NewCustomers.Values],
            content.IgnoredColumns,
            plan.Rows);
    }
}
