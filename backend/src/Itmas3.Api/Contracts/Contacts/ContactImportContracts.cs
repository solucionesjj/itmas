using System.Text.Json;
using Itmas3.Application.Contacts.Import;

namespace Itmas3.Api.Contracts.Contacts;

/// <summary>The file of POST /api/v1/contact-imports (SPEC-0013 §12.1).</summary>
public static class ContactImportContract
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public const string TemplateFileName = "plantilla-contactos.xlsx";

    /// <summary>The limit of every request of ITMas, also in Kestrel and nginx.</summary>
    public const int MaxFileBytes = 1_048_576;
}

public sealed record ContactImportCounts(int New, int Existing, int Repeated, int Invalid);

/// <summary>A row with data of the file. The data are the text read from it, also when the row has errors.</summary>
/// <param name="Row">The row number that Excel shows.</param>
/// <param name="Status"><c>new</c>, <c>existing</c>, <c>repeated</c> or <c>invalid</c>.</param>
/// <param name="DifferentFields">Names of the fields of this contract.</param>
public sealed record ContactImportRowResponse(
    int Row,
    string Status,
    string? Customer,
    string? Name,
    string? Position,
    string? Area,
    string? Email,
    string? PrimaryPhone,
    string? SecondaryPhone,
    string? WhatsApp,
    string? Notes,
    bool PossibleDuplicate,
    bool WithoutContactData,
    IReadOnlyList<string> DifferentFields,
    IReadOnlyList<string> Messages);

/// <param name="ImportId">Only when the import was confirmed.</param>
public sealed record ContactImportResponse(
    bool DryRun,
    Guid? ImportId,
    ContactImportCounts Counts,
    IReadOnlyList<string> NewCustomers,
    IReadOnlyList<string> IgnoredColumns,
    IReadOnlyList<ContactImportRowResponse> Rows);

internal static class ContactImportMapping
{
    public static ContactImportResponse Of(ContactImportResult result) => new(
        result.DryRun,
        result.ImportId,
        new ContactImportCounts(result.New, result.Existing, result.Repeated, result.Invalid),
        result.NewCustomers,
        result.IgnoredColumns,
        [.. result.Rows.Select(Of)]);

    private static ContactImportRowResponse Of(ImportRow row)
    {
        string? Value(ContactField field) => row.Values.GetValueOrDefault(field);
        return new ContactImportRowResponse(
            row.Number,
            Name(row.Status),
            Value(ContactField.Customer),
            Value(ContactField.Name),
            Value(ContactField.Position),
            Value(ContactField.Area),
            Value(ContactField.Email),
            Value(ContactField.PrimaryPhone),
            Value(ContactField.SecondaryPhone),
            Value(ContactField.WhatsApp),
            Value(ContactField.Notes),
            row.PossibleDuplicate,
            row.WithoutContactData,
            [.. row.DifferentFields.Select(Name)],
            row.Messages);
    }

    private static string Name<TEnum>(TEnum value)
        where TEnum : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
