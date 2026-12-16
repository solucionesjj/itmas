namespace Itmas3.Application.Contacts.Import;

/// <param name="Number">The row number that Excel shows.</param>
/// <param name="Values">The text of each cell with data, as it is in the file.</param>
/// <param name="CellErrors">The fields whose cell has an Excel error, such as <c>#N/A</c>.</param>
public sealed record WorkbookRow(int Number, IReadOnlyDictionary<ContactField, string> Values, IReadOnlyList<ContactField> CellErrors);

/// <param name="IgnoredColumns">Headers that are not recognized, to warn about them.</param>
public sealed record WorkbookContent(IReadOnlyList<WorkbookRow> Rows, IReadOnlyList<string> IgnoredColumns);

/// <summary>Reads the contacts of an Excel file and writes its template (SPEC-0013 §8.2). It only knows columns and rows, not the rules of the contacts.</summary>
public interface IContactWorkbook
{
    const int MaxRows = 2_000;

    /// <summary>Reads the rows with data. Throws <c>DomainException</c> (422) when the file is not acceptable.</summary>
    WorkbookContent Read(Stream content, CancellationToken cancellationToken);

    /// <summary>An empty file with the headers.</summary>
    byte[] CreateTemplate();
}
