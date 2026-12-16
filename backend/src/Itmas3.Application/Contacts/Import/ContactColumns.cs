using Itmas3.Domain.Contacts;

namespace Itmas3.Application.Contacts.Import;

/// <summary>The data of a contact that a file can bring, in the order of the template.</summary>
public enum ContactField
{
    Customer,
    Name,
    Position,
    Area,
    Email,
    PrimaryPhone,
    SecondaryPhone,
    WhatsApp,
    Notes,
}

/// <summary>
/// The headers of the Excel file (SPEC-0013 §8.2). They are compared ignoring case, accents and spaces; the first one of each
/// field is the header of the template.
/// </summary>
public static class ContactColumns
{
    private static readonly Dictionary<ContactField, string[]> Headers = new()
    {
        [ContactField.Customer] = ["Cliente", "Entidad"],
        [ContactField.Name] = ["Contacto", "Contacto (Nombre)", "Nombre"],
        [ContactField.Position] = ["Cargo"],
        [ContactField.Area] = ["Área", "Área a la que pertenece"],
        [ContactField.Email] = ["Correo electrónico", "Correo"],
        [ContactField.PrimaryPhone] = ["Número telefónico principal", "Teléfono principal", "Teléfono"],
        [ContactField.SecondaryPhone] = ["Número telefónico secundario", "Teléfono secundario"],
        [ContactField.WhatsApp] = ["Usuario WhatsApp", "WhatsApp"],
        [ContactField.Notes] = ["Notas"],
    };

    private static readonly Dictionary<string, ContactField> ByKey = Headers
        .SelectMany(pair => pair.Value.Select(header => (Key: TextKeys.Compact(header), Field: pair.Key)))
        .ToDictionary(item => item.Key, item => item.Field, StringComparer.Ordinal);

    /// <summary>The columns without which a file cannot be imported (RN-1).</summary>
    public static IReadOnlyList<ContactField> Required { get; } = [ContactField.Customer, ContactField.Name];

    /// <summary>The field of a header, or null when it is not recognized.</summary>
    public static ContactField? Match(string header) => ByKey.TryGetValue(TextKeys.Compact(header), out var field) ? field : null;

    public static string TemplateHeader(ContactField field) => Headers[field][0];
}
