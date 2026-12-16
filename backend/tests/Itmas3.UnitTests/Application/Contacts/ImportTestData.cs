using Itmas3.Application.Contacts.Import;

namespace Itmas3.UnitTests.Application.Contacts;

/// <summary>Rows of a file as the reader delivers them.</summary>
internal static class ImportTestData
{
    public static WorkbookRow Row(
        int number,
        string? customer,
        string? name,
        string? area = null,
        string? email = null,
        string? phone = null,
        string? notes = null,
        params ContactField[] cellErrors)
    {
        var values = new Dictionary<ContactField, string>();
        foreach (var (field, value) in new[]
        {
            (ContactField.Customer, customer), (ContactField.Name, name), (ContactField.Area, area),
            (ContactField.Email, email), (ContactField.PrimaryPhone, phone), (ContactField.Notes, notes),
        })
        {
            if (value is not null)
            {
                values[field] = value;
            }
        }

        return new WorkbookRow(number, values, cellErrors);
    }

    public static WorkbookContent File(params WorkbookRow[] rows) => new(rows, []);
}
