using System.Diagnostics.CodeAnalysis;
using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;

namespace Itmas3.Application.Contacts.Import;

public enum ImportRowStatus
{
    /// <summary>A contact that will be saved.</summary>
    New,

    /// <summary>The contact is already in ITMas and does not change (RN-10).</summary>
    Existing,

    /// <summary>A previous valid row is the same contact (RN-11).</summary>
    Repeated,

    /// <summary>The row breaks some rule and is not saved.</summary>
    Invalid,
}

/// <param name="Values">The text read from the file, also when it has errors.</param>
/// <param name="PossibleDuplicate">Another contact of the customer has the same email (RN-12).</param>
/// <param name="WithoutContactData">It has no phone, email or WhatsApp (RN-1).</param>
/// <param name="DifferentFields">Data of an omitted row that differ from the contact that stays (RN-14).</param>
/// <param name="Messages">Every error of the row.</param>
public sealed record ImportRow(
    int Number,
    ImportRowStatus Status,
    IReadOnlyDictionary<ContactField, string> Values,
    bool PossibleDuplicate,
    bool WithoutContactData,
    IReadOnlyList<ContactField> DifferentFields,
    IReadOnlyList<string> Messages);

/// <summary>What ITMas has now: the customers of the file by key, all their contacts, and the spelling of the areas of the file.</summary>
public sealed record ImportSnapshot(
    IReadOnlyDictionary<string, Customer> Customers,
    IReadOnlyList<Contact> Contacts,
    IReadOnlyDictionary<string, string> AreaSpellings);

public sealed record NewContact(string CustomerKey, ContactDetails Details);

/// <param name="NewCustomers">Key → name of the customers to create, in the order of the file.</param>
public sealed record ContactImportPlan(
    IReadOnlyList<ImportRow> Rows,
    IReadOnlyDictionary<string, string> NewCustomers,
    IReadOnlyList<NewContact> NewContacts);

/// <summary>
/// Decides what happens to each row of a file (SPEC-0013 RF-16, RN-10 to RN-14). It does not know Excel or the database, so the
/// preview and the confirmation apply exactly the same rules.
/// </summary>
public static class ContactImportClassifier
{
    public static ContactImportPlan Classify(WorkbookContent content, ImportSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(snapshot);

        var customerKeys = snapshot.Customers.Values.ToDictionary(customer => customer.Id, customer => customer.NameKey);
        var existing = snapshot.Contacts.ToDictionary(contact => (customerKeys[contact.CustomerId], contact.NameKey));
        var firstRows = new Dictionary<(string Customer, string Name), ContactDetails>();
        var areaSpellings = new Dictionary<string, string>(snapshot.AreaSpellings, StringComparer.Ordinal);
        var newCustomers = new OrderedDictionary<string, string>(StringComparer.Ordinal);
        var newContacts = new List<NewContact>();
        var rows = new List<ImportRow>(content.Rows.Count);

        foreach (var row in content.Rows)
        {
            if (!TryRead(row, out var customerName, out var details, out var errors))
            {
                rows.Add(new ImportRow(row.Number, ImportRowStatus.Invalid, row.Values, false, false, [], errors));
                continue;
            }

            var key = (Customer: TextKeys.Customer(customerName), Name: details.NameKey);
            var saved = existing.GetValueOrDefault(key);
            if (firstRows.TryGetValue(key, out var first))
            {
                var kept = saved is null ? ContactData.Of(first) : ContactData.Of(saved);
                rows.Add(new ImportRow(row.Number, ImportRowStatus.Repeated, row.Values, false, false, Differences(details, kept), []));
                continue;
            }

            firstRows.Add(key, details);
            if (saved is not null)
            {
                rows.Add(new ImportRow(row.Number, ImportRowStatus.Existing, row.Values, false, false, Differences(details, ContactData.Of(saved)), []));
                continue;
            }

            if (!snapshot.Customers.ContainsKey(key.Customer))
            {
                newCustomers.TryAdd(key.Customer, customerName);
            }

            newContacts.Add(new NewContact(key.Customer, WithKnownArea(details, areaSpellings)));
            rows.Add(new ImportRow(row.Number, ImportRowStatus.New, row.Values, false, !details.HasContactData, [], []));
        }

        return new ContactImportPlan(FlagPossibleDuplicates(rows, newContacts, snapshot, customerKeys), newCustomers, newContacts);
    }

    /// <summary>The customers and areas that the file names, to load what ITMas has of them.</summary>
    internal static (IReadOnlyCollection<string> Customers, IReadOnlyCollection<string> Areas) KeysOf(WorkbookContent content)
    {
        HashSet<string> Keys(ContactField field, Func<string, string> key) =>
            content.Rows.Select(row => row.Values.GetValueOrDefault(field)).OfType<string>().Select(key).Where(value => value.Length > 0).ToHashSet(StringComparer.Ordinal);

        return (Keys(ContactField.Customer, TextKeys.Customer), Keys(ContactField.Area, TextKeys.Compact));
    }

    private static bool TryRead(
        WorkbookRow row,
        [NotNullWhen(true)] out string? customerName,
        [NotNullWhen(true)] out ContactDetails? details,
        out IReadOnlyList<string> errors)
    {
        var found = row.CellErrors.Select(field => $"La celda de {ContactColumns.TemplateHeader(field)} tiene un error de Excel.").ToList();
        customerName = null;
        try
        {
            customerName = Customer.ValidName(Required(row, ContactField.Customer));
        }
        catch (DomainException exception)
        {
            found.Add(exception.Message);
        }

        string? Value(ContactField field) => row.Values.GetValueOrDefault(field);
        var draft = new ContactDraft(
            Required(row, ContactField.Name),
            Value(ContactField.Position),
            Value(ContactField.Area),
            Value(ContactField.Email),
            Value(ContactField.PrimaryPhone),
            Value(ContactField.SecondaryPhone),
            Value(ContactField.WhatsApp),
            Value(ContactField.Notes));
        ContactDetails.TryCreate(draft, out details, out var detailErrors);
        found.AddRange(detailErrors);

        errors = found;
        return found.Count == 0 && customerName is not null && details is not null;
    }

    /// <summary>A required cell with an Excel error is already reported: it does not also count as missing.</summary>
    private static string? Required(WorkbookRow row, ContactField field) =>
        row.CellErrors.Contains(field) ? "x" : row.Values.GetValueOrDefault(field);

    private static ContactDetails WithKnownArea(ContactDetails details, Dictionary<string, string> spellings)
    {
        if (details.AreaKey is not { } key)
        {
            return details;
        }

        if (spellings.TryGetValue(key, out var spelling))
        {
            return details.WithArea(spelling);
        }

        spellings.Add(key, details.Area!);
        return details;
    }

    private static List<ImportRow> FlagPossibleDuplicates(
        List<ImportRow> rows, List<NewContact> newContacts, ImportSnapshot snapshot, Dictionary<Guid, string> customerKeys)
    {
        var emails = snapshot.Contacts.Where(contact => contact.Email is not null).Select(contact => (Customer: customerKeys[contact.CustomerId], contact.Email))
            .Concat(newContacts.Where(contact => contact.Details.Email is not null).Select(contact => (Customer: contact.CustomerKey, contact.Details.Email)))
            .CountBy(item => item)
            .ToDictionary();

        var next = 0;
        return
        [
            .. rows.Select(row =>
            {
                if (row.Status != ImportRowStatus.New)
                {
                    return row;
                }

                // The new rows and the new contacts are in the same order.
                var contact = newContacts[next++];
                return contact.Details.Email is { } email && emails[(contact.CustomerKey, email)] > 1 ? row with { PossibleDuplicate = true } : row;
            }),
        ];
    }

    private static List<ContactField> Differences(ContactDetails file, ContactData kept)
    {
        var different = new List<ContactField>();
        void Compare(ContactField field, string? fromFile, string? current, Func<string, string, bool> same)
        {
            if (fromFile is not null && (current is null || !same(fromFile, current)))
            {
                different.Add(field);
            }
        }

        static bool SameText(string a, string b) => string.Equals(a, b, StringComparison.Ordinal);

        Compare(ContactField.Position, file.Position, kept.Position, SameText);
        Compare(ContactField.Area, file.AreaKey, kept.AreaKey, SameText);
        Compare(ContactField.Email, file.Email, kept.Email, SameText);
        Compare(ContactField.PrimaryPhone, file.PrimaryPhone, kept.PrimaryPhone, PhoneNumber.AreSame);
        Compare(ContactField.SecondaryPhone, file.SecondaryPhone, kept.SecondaryPhone, PhoneNumber.AreSame);
        Compare(ContactField.WhatsApp, file.WhatsApp, kept.WhatsApp, SameText);
        Compare(ContactField.Notes, file.Notes, kept.Notes, SameText);
        return different;
    }

    /// <summary>The data that stay, whether they come from ITMas or from a previous row.</summary>
    private sealed record ContactData(
        string? Position, string? AreaKey, string? Email, string? PrimaryPhone, string? SecondaryPhone, string? WhatsApp, string? Notes)
    {
        public static ContactData Of(Contact contact) =>
            new(contact.Position, contact.AreaKey, contact.Email, contact.PrimaryPhone, contact.SecondaryPhone, contact.WhatsApp, contact.Notes);

        public static ContactData Of(ContactDetails details) =>
            new(details.Position, details.AreaKey, details.Email, details.PrimaryPhone, details.SecondaryPhone, details.WhatsApp, details.Notes);
    }
}
