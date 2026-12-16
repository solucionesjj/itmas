using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Itmas3.Application.Contacts.Import;
using Itmas3.Domain.Common;

namespace Itmas3.Infrastructure.Contacts;

/// <summary>
/// Reads and writes the .xlsx of the contact import with Open XML (SPEC-0013 §8.2, §10.3). The file comes from a person, so it is
/// not trusted: its parts, its size once expanded and its text have a limit, and it is read element by element, never whole.
/// Formulas are not calculated, links are not followed and a DTD is an error.
/// </summary>
internal sealed partial class OpenXmlContactWorkbook : IContactWorkbook
{
    private const int MaxParts = 200;

    /// <summary>The sheet and the shared texts, once expanded.</summary>
    private const long MaxCharactersInPart = 20_000_000;

    /// <summary>The list of parts and all their relations together, which the library keeps whole in memory.</summary>
    private const long MaxPackageIndexBytes = 1_000_000;

    /// <summary>Text kept in total. 2 000 rows with everything full are less than this; a shared text used in every row is more.</summary>
    private const int MaxKeptCharacters = 5_000_000;

    /// <summary>What a cell of Excel admits. A longer text, used in many cells, would be processed once in each of them.</summary>
    private const int MaxCellCharacters = 32_767;

    /// <summary>Elements inside elements. A sheet has about ten; the XML and Open XML readers keep state of every open one.</summary>
    private const int MaxDepth = 64;

    /// <summary>The columns that a sheet of Excel has (XFD), and so the cells of a row.</summary>
    private const int MaxColumns = 16_384;

    /// <summary>No header is longer, so it is not compared.</summary>
    private const int MaxHeaderLength = 1_000;

    private const int MaxLabelLength = 100;

    private const string Unreadable = "No se pudo leer el archivo. Guárdalo como libro de Excel (.xlsx) sin contraseña.";

    private static readonly ContactField[] TextFields = [ContactField.PrimaryPhone, ContactField.SecondaryPhone, ContactField.WhatsApp];

    public WorkbookContent Read(Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            CheckPackage(content);
            content.Position = 0;
            var settings = new OpenSettings { MaxCharactersInPart = MaxCharactersInPart, AutoSave = false };
            using var document = SpreadsheetDocument.Open(content, isEditable: false, settings);
            if (document.DocumentType != SpreadsheetDocumentType.Workbook || document.WorkbookPart is not { } workbook)
            {
                throw new InvalidDataException();
            }

            CheckDepth(workbook, cancellationToken);
            var sheet = FirstVisibleSheet(workbook);
            CheckDepth(sheet, cancellationToken);
            return ReadSheet(sheet, ReadSharedTexts(workbook.SharedStringTablePart, cancellationToken), cancellationToken);
        }
        catch (Exception exception) when (IsUnreadable(exception))
        {
            // Without the cause: its message can quote the contents of the file.
            throw new DomainException(Unreadable);
        }
    }

    /// <summary>What ZIP, Packaging, XML and Open XML throw with a file that is not valid. A cancellation is none of them.</summary>
    private static bool IsUnreadable(Exception exception) => exception
        is InvalidDataException or OpenXmlPackageException or XmlException or FormatException or ArgumentException
        or InvalidOperationException or NotSupportedException or OverflowException or IOException;

    private static void CheckPackage(Stream content)
    {
        using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count > MaxParts
            || archive.Entries.Any(entry => IsPiece(entry.FullName))
            || archive.Entries.Where(entry => IsPackageIndex(entry.FullName)).Sum(entry => entry.Length) > MaxPackageIndexBytes)
        {
            throw new InvalidDataException();
        }
    }

    private static bool IsPackageIndex(string path) =>
        path.EndsWith(".rels", StringComparison.OrdinalIgnoreCase) || path.EndsWith("[Content_Types].xml", StringComparison.OrdinalIgnoreCase);

    /// <summary>A part split in pieces (<c>x.rels/[0].last.piece</c>), which Excel never writes and would hide its real name.</summary>
    private static bool IsPiece(string path) => path.EndsWith(".piece", StringComparison.OrdinalIgnoreCase);

    /// <summary>Goes through a part before Open XML does, and stops at the first element that is too deep.</summary>
    private static void CheckDepth(OpenXmlPart part, CancellationToken cancellationToken)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxCharactersInPart };
        using var content = part.GetStream(FileMode.Open, FileAccess.Read);
        using var reader = XmlReader.Create(content, settings);
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.Depth > MaxDepth)
            {
                throw new InvalidDataException();
            }
        }
    }

    private static WorksheetPart FirstVisibleSheet(WorkbookPart workbook)
    {
        using var reader = OpenXmlReader.Create(workbook);
        while (reader.Read())
        {
            if (reader.ElementType != typeof(Sheet) || !reader.IsStartElement || Attribute(reader, "state") is not (null or "visible"))
            {
                continue;
            }

            // A chart can also be a sheet.
            var id = reader.Attributes.First(attribute => attribute is { LocalName: "id", NamespaceUri.Length: > 0 }).Value;
            if (id is not null && workbook.GetPartById(id) is WorksheetPart sheet)
            {
                return sheet;
            }
        }

        throw new InvalidDataException();
    }

    private static List<string> ReadSharedTexts(SharedStringTablePart? part, CancellationToken cancellationToken)
    {
        var texts = new List<string>();
        if (part is null)
        {
            return texts;
        }

        CheckDepth(part, cancellationToken);
        using var reader = OpenXmlReader.Create(part);
        while (reader.Read())
        {
            if (reader.ElementType == typeof(SharedStringItem) && reader.IsStartElement)
            {
                cancellationToken.ThrowIfCancellationRequested();
                texts.Add(ReadText(reader, typeof(SharedStringItem)));
            }
        }

        return texts;
    }

    /// <summary>The text of an item until its end, with its formatted pieces and without the phonetic guide.</summary>
    private static string ReadText(OpenXmlReader reader, Type container)
    {
        var text = new StringBuilder();
        var phonetic = false;
        while (reader.Read() && !(reader.IsEndElement && reader.ElementType == container))
        {
            if (reader.ElementType == typeof(PhoneticRun))
            {
                phonetic = reader.IsStartElement;
            }
            else if (reader.IsStartElement && reader.ElementType == typeof(Text) && !phonetic)
            {
                text.Append(reader.GetText());
            }
        }

        return Decode(text.ToString());
    }

    private static WorkbookContent ReadSheet(WorksheetPart sheet, List<string> sharedTexts, CancellationToken cancellationToken)
    {
        var contents = new SheetContents();
        using var reader = OpenXmlReader.Create(sheet);
        var rowNumber = 0;
        while (reader.Read())
        {
            if (reader.ElementType != typeof(Row) || !reader.IsStartElement)
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            rowNumber = Attribute(reader, "r") is { } number ? int.Parse(number, NumberStyles.None, CultureInfo.InvariantCulture) : rowNumber + 1;
            contents.Add(rowNumber, ReadRow(reader, sharedTexts, cancellationToken));
        }

        return contents.ToContent();
    }

    /// <summary>The cells with data of the row where the reader is.</summary>
    private static List<SheetCell> ReadRow(OpenXmlReader reader, List<string> sharedTexts, CancellationToken cancellationToken)
    {
        var cells = new List<SheetCell>();
        var column = -1;
        var read = 0;
        while (reader.Read() && !(reader.IsEndElement && reader.ElementType == typeof(Row)))
        {
            if (reader.ElementType != typeof(Cell) || !reader.IsStartElement)
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            column = Attribute(reader, "r") is { } reference ? ColumnOf(reference) : column + 1;
            if (column >= MaxColumns || ++read > MaxColumns)
            {
                throw new InvalidDataException();
            }

            var type = Attribute(reader, "t");
            var text = ReadCell(reader, type, sharedTexts);
            if (text.Length > 0)
            {
                cells.Add(new SheetCell(column, text, type == "e"));
            }
        }

        return cells;
    }

    private static string ReadCell(OpenXmlReader reader, string? type, List<string> sharedTexts)
    {
        var value = string.Empty;
        var inline = string.Empty;
        while (reader.Read() && !(reader.IsEndElement && reader.ElementType == typeof(Cell)))
        {
            if (!reader.IsStartElement)
            {
                continue;
            }

            if (reader.ElementType == typeof(CellValue))
            {
                value = reader.GetText();
            }
            else if (reader.ElementType == typeof(InlineString))
            {
                inline = ReadText(reader, typeof(InlineString));
            }
        }

        return type switch
        {
            "inlineStr" => inline,
            _ when string.IsNullOrWhiteSpace(value) => string.Empty,
            "s" => sharedTexts[int.Parse(value, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture)],
            "b" => value.Trim() is "1" or "true" ? "VERDADERO" : "FALSO",
            null or "n" => Clean(Number(value)),
            _ => Decode(value),
        };
    }

    /// <summary>All the digits of a number: Excel can store 3000000001 as 3.000000001E9. One out of the range of a decimal stays as it is.</summary>
    private static string Number(string value) =>
        decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("0.############################", CultureInfo.InvariantCulture)
            : value;

    /// <summary><c>B7</c> → 1.</summary>
    private static int ColumnOf(string reference)
    {
        var column = 0;
        foreach (var letter in reference.TakeWhile(char.IsAsciiLetter))
        {
            column = checked((column * 26) + (char.ToUpperInvariant(letter) - 'A' + 1));
        }

        return column > 0 ? column - 1 : throw new InvalidDataException();
    }

    /// <summary><c>0</c> → A, <c>26</c> → AA.</summary>
    private static string ColumnName(int column)
    {
        var name = string.Empty;
        for (var rest = column + 1; rest > 0; rest = (rest - 1) / 26)
        {
            name = (char)('A' + ((rest - 1) % 26)) + name;
        }

        return name;
    }

    private static string? Attribute(OpenXmlReader reader, string name) =>
        reader.Attributes.FirstOrDefault(attribute => attribute.LocalName == name && string.IsNullOrEmpty(attribute.NamespaceUri)).Value;

    /// <summary>Excel stores the characters that XML does not admit, and the carriage return, as <c>_x000D_</c>.</summary>
    private static string Decode(string text) => Clean(
        text.Contains("_x", StringComparison.Ordinal)
            ? EscapedCharacter().Replace(text, match => ((char)int.Parse(match.Groups[1].ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString())
            : text);

    /// <summary>The text of a cell without the space around it, so a blank one is empty. It is done once, also for the shared texts.</summary>
    private static string Clean(string text)
    {
        var clean = text.Trim();
        return clean.Length <= MaxCellCharacters ? clean : throw new InvalidDataException();
    }

    [GeneratedRegex("_x([0-9A-Fa-f]{4})_", RegexOptions.CultureInvariant)]
    private static partial Regex EscapedCharacter();

    private sealed record SheetCell(int Column, string Text, bool IsError);

    /// <summary>Turns the rows of the sheet, in order, into the rows of contacts: the first one with data has the headers.</summary>
    private sealed class SheetContents
    {
        private readonly List<WorkbookRow> _rows = [];
        private readonly SortedDictionary<int, string> _ignored = [];
        private Dictionary<int, ContactField>? _columns;
        private int _characters;

        public void Add(int number, List<SheetCell> cells)
        {
            if (cells.Count == 0)
            {
                return;
            }

            if (_columns is null)
            {
                _columns = ReadHeaders(cells);
                return;
            }

            var values = new Dictionary<ContactField, string>();
            var errors = new List<ContactField>();
            foreach (var cell in cells)
            {
                if (!_columns.TryGetValue(cell.Column, out var field))
                {
                    _ignored.TryAdd(cell.Column, $"Columna {ColumnName(cell.Column)} (sin encabezado)");
                }
                else if (cell.IsError)
                {
                    errors.Add(field);
                }
                else
                {
                    _characters += cell.Text.Length;
                    if (_characters > MaxKeptCharacters)
                    {
                        throw new DomainException("El archivo tiene demasiado texto. Divídelo en varios.");
                    }

                    values[field] = cell.Text;
                }
            }

            if (values.Count == 0 && errors.Count == 0)
            {
                // Only ignored columns have data: a numbered sheet, for example. It is not a contact.
                return;
            }

            if (_rows.Count == IContactWorkbook.MaxRows)
            {
                throw new DomainException($"El archivo tiene más de {IContactWorkbook.MaxRows} filas con datos. Divídelo en varios.");
            }

            _rows.Add(new WorkbookRow(number, values, errors));
        }

        public WorkbookContent ToContent() =>
            _columns is null ? throw new DomainException("El archivo no tiene datos.") : new WorkbookContent(_rows, [.. _ignored.Values]);

        private Dictionary<int, ContactField> ReadHeaders(List<SheetCell> cells)
        {
            var columns = new Dictionary<int, ContactField>();
            var headers = new Dictionary<ContactField, string>();
            foreach (var cell in cells)
            {
                var label = Label(cell.Text);
                if (cell.Text.Length > MaxHeaderLength || ContactColumns.Match(cell.Text) is not { } field)
                {
                    _ignored[cell.Column] = label;
                }
                else if (headers.TryGetValue(field, out var first))
                {
                    throw new DomainException($"Las columnas «{first}» y «{label}» son el mismo dato. Deja solo una.");
                }
                else
                {
                    headers.Add(field, label);
                    columns.Add(cell.Column, field);
                }
            }

            foreach (var missing in ContactColumns.Required.Where(field => !headers.ContainsKey(field)))
            {
                throw new DomainException(
                    $"Falta la columna «{ContactColumns.TemplateHeader(missing)}». Los encabezados deben estar en la primera fila con datos.");
            }

            return columns;
        }

        /// <summary>A header to show in a message: in one line and not longer than a sensible header.</summary>
        private static string Label(string header)
        {
            var start = header.Length <= MaxHeaderLength ? header : header[..MaxHeaderLength];
            var line = string.Join(' ', start.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return line.Length <= MaxLabelLength ? line : string.Concat(line.AsSpan(0, MaxLabelLength), "…");
        }
    }

    public byte[] CreateTemplate()
    {
        using var buffer = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(buffer, SpreadsheetDocumentType.Workbook))
        {
            var workbook = document.AddWorkbookPart();
            workbook.AddNewPart<WorkbookStylesPart>().Stylesheet = TemplateStyles();
            var sheet = workbook.AddNewPart<WorksheetPart>();
            var fields = Enum.GetValues<ContactField>();
            sheet.Worksheet = new Worksheet(
                new Columns(fields.Select((field, index) => new Column
                {
                    Min = (uint)index + 1,
                    Max = (uint)index + 1,
                    Width = 28,
                    CustomWidth = true,
                    Style = TextFields.Contains(field) ? TextStyle : 0u,
                })),
                new SheetData(new Row(fields.Select((field, index) => new Cell(new InlineString(new Text(ContactColumns.TemplateHeader(field))))
                {
                    CellReference = $"{ColumnName(index)}1",
                    DataType = CellValues.InlineString,
                    StyleIndex = HeaderStyle,
                }))
                {
                    RowIndex = 1,
                }));
            workbook.Workbook = new Workbook(new Sheets(new Sheet { Name = "Contactos", SheetId = 1, Id = workbook.GetIdOfPart(sheet) }));
        }

        return buffer.ToArray();
    }

    // Positions in the cell formats of TemplateStyles.
    private const uint HeaderStyle = 1;
    private const uint TextStyle = 2;

    /// <summary>Normal, bold for the headers, and text (49) so Excel does not turn a phone into a number.</summary>
    private static Stylesheet TemplateStyles() => new(
        new Fonts(
            new Font(new FontSize { Val = 11 }, new FontName { Val = "Calibri" }),
            new Font(new Bold(), new FontSize { Val = 11 }, new FontName { Val = "Calibri" })),
        new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }), new Fill(new PatternFill { PatternType = PatternValues.Gray125 })),
        new Borders(new Border(new LeftBorder(), new RightBorder(), new TopBorder(), new BottomBorder(), new DiagonalBorder())),
        new CellStyleFormats(new CellFormat()),
        new CellFormats(
            new CellFormat(),
            new CellFormat { FontId = 1, ApplyFont = true },
            new CellFormat { NumberFormatId = 49, ApplyNumberFormat = true }));
}
