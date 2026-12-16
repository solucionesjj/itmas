using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace Itmas3.UnitTests.Infrastructure.Contacts;

/// <summary>
/// Writes .xlsx files part by part, without the library under test, so the tests control the exact XML: also the one that Excel
/// would never write. The integration tests use this same file. No .xlsx is ever saved in the repository.
/// </summary>
internal sealed class WorkbookBuilder
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Declaration = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";

    private readonly List<(string Name, string? State, string Xml)> _sheets = [];
    private readonly List<(string Path, string Content)> _extraParts = [];
    private string? _sharedStrings;
    private string _documentType = ContentType + ".main+xml";

    /// <summary>A file with one sheet of texts; a null is a cell that is not in the file.</summary>
    public static byte[] Of(params string?[][] rows) =>
        new WorkbookBuilder().Sheet(string.Concat(rows.Select((row, index) => Row(index + 1, [.. row.Select((value, column) => value is null ? string.Empty : Text(column, index + 1, value))])))).Build();

    /// <summary>The XML of a row with the cells given.</summary>
    public static string Row(int number, params string[] cells) => $"<row r=\"{number}\">{string.Concat(cells)}</row>";

    /// <summary>The XML of a cell with its text in place.</summary>
    public static string Text(int column, int row, string value) =>
        $"<c r=\"{(char)('A' + column)}{row.ToString(CultureInfo.InvariantCulture)}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(value)}</t></is></c>";

    /// <summary>Adds a sheet with the rows given as XML.</summary>
    public WorkbookBuilder Sheet(string rows, string name = "Hoja", string? state = null) =>
        RawSheet($"{Declaration}<worksheet xmlns=\"{Main}\"><sheetData>{rows}</sheetData></worksheet>", name, state);

    /// <summary>Adds a sheet with the whole XML of its part.</summary>
    public WorkbookBuilder RawSheet(string xml, string name = "Hoja", string? state = null)
    {
        _sheets.Add(($"{name}{_sheets.Count + 1}", state, xml));
        return this;
    }

    /// <summary>The items (<c>&lt;si&gt;</c>) of the table of shared texts.</summary>
    public WorkbookBuilder SharedStrings(string items)
    {
        _sharedStrings = $"{Declaration}<sst xmlns=\"{Main}\">{items}</sst>";
        return this;
    }

    public WorkbookBuilder MacroEnabled()
    {
        _documentType = "application/vnd.ms-excel.sheet.macroEnabled.main+xml";
        return this;
    }

    /// <summary>Adds any other file to the ZIP.</summary>
    public WorkbookBuilder Part(string path, string content)
    {
        _extraParts.Add((path, content));
        return this;
    }

    /// <summary>Links the first sheet to an address, as Excel does with an email that is typed in a cell.</summary>
    public WorkbookBuilder Hyperlink(string target) => Part(
        "xl/worksheets/_rels/sheet1.xml.rels",
        $"{Declaration}<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"{Relationships}/hyperlink\" Target=\"{SecurityElement.Escape(target)}\" TargetMode=\"External\"/></Relationships>");

    public byte[] Build()
    {
        var parts = new List<(string Path, string Content)>
        {
            ("[Content_Types].xml", ContentTypes()),
            ("_rels/.rels", Relations([("officeDocument", "xl/workbook.xml")])),
            ("xl/workbook.xml", Workbook()),
            ("xl/_rels/workbook.xml.rels", Relations([.. _sheets.Select((_, index) => ("worksheet", $"worksheets/sheet{index + 1}.xml")), .. SharedRelation()])),
        };
        parts.AddRange(_sheets.Select((sheet, index) => ($"xl/worksheets/sheet{index + 1}.xml", sheet.Xml)));
        if (_sharedStrings is not null)
        {
            parts.Add(("xl/sharedStrings.xml", _sharedStrings));
        }

        return Zip([.. parts, .. _extraParts]);
    }

    public static byte[] Zip(params (string Path, string Content)[] parts)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in parts)
            {
                using var stream = archive.CreateEntry(path).Open();
                stream.Write(Encoding.UTF8.GetBytes(content));
            }
        }

        return buffer.ToArray();
    }

    private (string Type, string Target)[] SharedRelation() => _sharedStrings is null ? [] : [("sharedStrings", "sharedStrings.xml")];

    private string ContentTypes() =>
        $"{Declaration}<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
        + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>"
        + $"<Override PartName=\"/xl/workbook.xml\" ContentType=\"{_documentType}\"/>"
        + string.Concat(_sheets.Select((_, index) =>
            $"<Override PartName=\"/xl/worksheets/sheet{index + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"))
        + (_sharedStrings is null ? string.Empty : "<Override PartName=\"/xl/sharedStrings.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sharedStrings+xml\"/>")
        + "</Types>";

    private string Workbook() =>
        $"{Declaration}<workbook xmlns=\"{Main}\" xmlns:r=\"{Relationships}\"><sheets>"
        + string.Concat(_sheets.Select((sheet, index) =>
            $"<sheet name=\"{sheet.Name}\" sheetId=\"{index + 1}\"{(sheet.State is null ? string.Empty : $" state=\"{sheet.State}\"")} r:id=\"rId{index + 1}\"/>"))
        + "</sheets></workbook>";

    private static string Relations(IEnumerable<(string Type, string Target)> relations) =>
        $"{Declaration}<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + string.Concat(relations.Select((relation, index) => $"<Relationship Id=\"rId{index + 1}\" Type=\"{Relationships}/{relation.Type}\" Target=\"{relation.Target}\"/>"))
        + "</Relationships>";
}
