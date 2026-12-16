using System.Diagnostics.CodeAnalysis;
using Itmas3.Domain.Common;

namespace Itmas3.Domain.Contacts;

/// <summary>The data of a contact as it was written, before validating it.</summary>
public sealed record ContactDraft(
    string? Name,
    string? Position,
    string? Area,
    string? Email,
    string? PrimaryPhone,
    string? SecondaryPhone,
    string? WhatsApp,
    string? Notes);

/// <summary>Validated and normalized data of a contact (SPEC-0013 RN-1, RN-2, RN-6, RN-8 and RN-9). Only the name is required.</summary>
public sealed record ContactDetails
{
    public const int MaxNameLength = 120;
    public const int MaxPositionLength = 120;
    public const int MaxAreaLength = 80;
    public const int MaxWhatsAppLength = 60;
    public const int MaxNotesLength = 1000;

    private ContactDetails(string name)
    {
        Name = name;
    }

    public string Name { get; private init; }

    public string? Position { get; private init; }

    public string? Area { get; private init; }

    public string? Email { get; private init; }

    public string? PrimaryPhone { get; private init; }

    public string? SecondaryPhone { get; private init; }

    public string? WhatsApp { get; private init; }

    public string? Notes { get; private init; }

    /// <summary>Identity of the contact inside its customer (RN-4).</summary>
    public string NameKey => TextKeys.Compact(Name);

    /// <summary>Identity of the area (RN-5), or null without an area.</summary>
    public string? AreaKey => Area is null ? null : TextKeys.Compact(Area);

    /// <summary>Whether there is any way to reach the person: phones, email or WhatsApp.</summary>
    public bool HasContactData => Email is not null || PrimaryPhone is not null || SecondaryPhone is not null || WhatsApp is not null;

    /// <summary>Validates the data. Throws with the first error.</summary>
    public static ContactDetails Create(ContactDraft draft) =>
        TryCreate(draft, out var details, out var errors) ? details : throw new DomainException(errors[0]);

    /// <summary>Validates the data and reports every error, in the order of the fields.</summary>
    public static bool TryCreate(ContactDraft draft, [NotNullWhen(true)] out ContactDetails? details, out IReadOnlyList<string> errors)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var found = new List<string>();
        string? Read(Func<string?> read)
        {
            try
            {
                return read();
            }
            catch (DomainException exception)
            {
                found.Add(exception.Message);
                return null;
            }
        }

        var candidate = new ContactDetails(Read(() => ContactText.RequiredLine(draft.Name, MaxNameLength, "El nombre del contacto")) ?? string.Empty)
        {
            Position = Read(() => ContactText.OptionalLine(draft.Position, MaxPositionLength, "El cargo")),
            Area = Read(() => ContactText.OptionalLine(draft.Area, MaxAreaLength, "El área")),
            Email = Read(() => ValidEmail(draft.Email)),
            PrimaryPhone = Read(() => PhoneNumber.Normalize(draft.PrimaryPhone, "El teléfono principal")),
            SecondaryPhone = Read(() => PhoneNumber.Normalize(draft.SecondaryPhone, "El teléfono secundario")),
            WhatsApp = Read(() => ContactText.OptionalLine(draft.WhatsApp, MaxWhatsAppLength, "El usuario de WhatsApp")),
            Notes = Read(() => ContactText.OptionalText(draft.Notes, MaxNotesLength, "El campo de notas")),
        };

        errors = found;
        details = found.Count == 0 ? candidate : null;
        return details is not null;
    }

    /// <summary>The same data with the spelling of the area that already exists (RN-5).</summary>
    public ContactDetails WithArea(string area) =>
        this with { Area = ContactText.OptionalLine(area, MaxAreaLength, "El área") };

    private static string? ValidEmail(string? value)
    {
        var email = ContactText.OptionalLine(value, EmailAddress.MaxLength, "El correo");
        return email is null
            ? null
            : EmailAddress.Normalize(email)
                ?? throw new DomainException("El correo no es válido. Escribe una sola dirección, como nombre@dominio.com.");
    }
}
