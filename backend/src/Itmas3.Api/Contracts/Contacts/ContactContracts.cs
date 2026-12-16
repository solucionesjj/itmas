using System.ComponentModel.DataAnnotations;
using Itmas3.Application.Contacts.Customers;
using Itmas3.Application.Contacts.People;
using Itmas3.Application.Contacts.Queries;
using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;

namespace Itmas3.Api.Contracts.Contacts;

/// <summary>Shared rules of the contacts contract (SPEC-0013 §12.1).</summary>
public static class ContactsContract
{
    public const string SortPattern = "^-?(customer|name|area)$";

    public const int MaxSearchLength = 100;

    /// <summary>Keeps the offset of a page inside the range of an integer.</summary>
    public const int MaxPage = 1_000_000;
}

/// <summary>
/// POST /api/v1/contacts and PUT /api/v1/contacts/{id}. Only the customer and the name are required; that they are missing is
/// answered by the domain (422), with a message in Spanish.
/// </summary>
public sealed record ContactRequest(
    Guid CustomerId,
    [StringLength(ContactDetails.MaxNameLength)] string? Name,
    [StringLength(ContactDetails.MaxPositionLength)] string? Position,
    [StringLength(ContactDetails.MaxAreaLength)] string? Area,
    [StringLength(EmailAddress.MaxLength)] string? Email,
    [StringLength(PhoneNumber.MaxLength)] string? PrimaryPhone,
    [StringLength(PhoneNumber.MaxLength)] string? SecondaryPhone,
    [StringLength(ContactDetails.MaxWhatsAppLength)] string? WhatsApp,
    [StringLength(ContactDetails.MaxNotesLength)] string? Notes)
{
    public ContactInput ToInput() =>
        new(CustomerId, new ContactDraft(Name, Position, Area, Email, PrimaryPhone, SecondaryPhone, WhatsApp, Notes));
}

/// <param name="Number">The number as it was written.</param>
/// <param name="Dial">The number to dial: only digits, with the leading plus if it has one (RN-6).</param>
public sealed record PhoneResponse(string Number, string Dial);

public sealed record ContactResponse(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string Name,
    string? Position,
    string? Area,
    string? Email,
    PhoneResponse? PrimaryPhone,
    PhoneResponse? SecondaryPhone,
    string? WhatsApp,
    string? Notes,
    int Revision);

public sealed record ContactAreaResponse(string Name, int Count);

public sealed record ContactAreasResponse(IReadOnlyList<ContactAreaResponse> Items, int WithoutArea);

public sealed record CustomerRequest([StringLength(Customer.MaxNameLength)] string? Name);

public sealed record CustomerResponse(Guid Id, string Name, int ContactCount, int Revision);

public sealed record MergeCustomersRequest(Guid TargetCustomerId);

public sealed record CustomerMergeResponse(bool DryRun, CustomerResponse Target, int MovedContacts, IReadOnlyList<string> ConflictingContacts);

internal static class ContactMapping
{
    public static ContactResponse Of(ContactView view) => new(
        view.Id,
        view.CustomerId,
        view.CustomerName,
        view.Name,
        view.Position,
        view.Area,
        view.Email,
        Phone(view.PrimaryPhone),
        Phone(view.SecondaryPhone),
        view.WhatsApp,
        view.Notes,
        view.Revision);

    public static CustomerResponse Of(CustomerView view) => new(view.Id, view.Name, view.ContactCount, view.Revision);

    public static CustomerMergeResponse Of(CustomerMergeResult result, bool dryRun) => new(
        dryRun,
        new CustomerResponse(result.Target.Id, result.Target.Name, result.TargetContactCount, result.Target.Revision),
        result.MovedContacts,
        result.ConflictingContacts);

    private static PhoneResponse? Phone(string? number) => number is null ? null : new PhoneResponse(number, PhoneNumber.Dial(number));
}
