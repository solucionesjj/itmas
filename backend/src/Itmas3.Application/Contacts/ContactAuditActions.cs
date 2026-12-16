using System.Text.Json.Serialization;
using Itmas3.Domain.Contacts;

namespace Itmas3.Application.Contacts;

/// <summary>Audit actions of the emergency contacts (SPEC-0013 §12.3), written to the shared audit log.</summary>
public static class ContactAuditActions
{
    public const string ContactCreated = "contacts.contact.created";
    public const string ContactUpdated = "contacts.contact.updated";
    public const string ContactDeleted = "contacts.contact.deleted";
    public const string CustomerCreated = "contacts.customer.created";
    public const string CustomerUpdated = "contacts.customer.updated";
    public const string CustomerDeleted = "contacts.customer.deleted";
    public const string CustomerMerged = "contacts.customer.merged";
    public const string ImportCompleted = "contacts.import.completed";

    public const string ContactResourceType = "contact";
    public const string CustomerResourceType = "customer";
    public const string ImportResourceType = "contact-import";
}

/// <summary>Audited views (§12.3): every field of the contact with the name of its customer, or the name of the customer.</summary>
internal static class ContactAuditViews
{
    public static object Of(Contact contact, string customerName, Guid? importId = null) => new ContactAuditView(
        contact.CustomerId,
        customerName,
        contact.Name,
        contact.Position,
        contact.Area,
        contact.Email,
        contact.PrimaryPhone,
        contact.SecondaryPhone,
        contact.WhatsApp,
        contact.Notes,
        contact.Revision,
        importId);

    public static object Of(Customer customer, Guid? importId = null) => new CustomerAuditView(customer.Name, customer.Revision, importId);

    private sealed record ContactAuditView(
        Guid CustomerId,
        string CustomerName,
        string Name,
        string? Position,
        string? Area,
        string? Email,
        string? PrimaryPhone,
        string? SecondaryPhone,
        string? WhatsApp,
        string? Notes,
        int Revision,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ImportId);

    private sealed record CustomerAuditView(
        string Name,
        int Revision,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ImportId);
}
