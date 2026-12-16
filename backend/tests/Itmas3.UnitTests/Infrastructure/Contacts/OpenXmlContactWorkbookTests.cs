using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Itmas3.Application.Contacts.Import;
using Itmas3.Domain.Common;
using Itmas3.Infrastructure.Contacts;

namespace Itmas3.UnitTests.Infrastructure.Contacts;

/// <summary>SPEC-0013 §8.2, CA-17 and CA-18: what is read from an Excel file, and the files that are rejected.</summary>
public sealed class OpenXmlContactWorkbookTests
{
    private const string Unreadable = "No se pudo leer el archivo. Guárdalo como libro de Excel (.xlsx) sin contraseña.";

    private static readonly string[] Headers = ["Cliente", "Contacto"];

    private static WorkbookContent Read(byte[] file)
    {
        using var stream = new MemoryStream(file);
        return new OpenXmlContactWorkbook().Read(stream, TestContext.Current.CancellationToken);
    }

    private static string Rejected(byte[] file) => Assert.Throws<DomainException>(() => Read(file)).Message;

    private static string HeaderRow(params string[] headers) => WorkbookBuilder.Row(1, [.. headers.Select((header, column) => WorkbookBuilder.Text(column, 1, header))]);

    [Fact]
    public void CA17_reads_numbers_headers_in_any_order_and_variants()
    {
        var file = new WorkbookBuilder()
            .SharedStrings(
                "<si><t>Acme</t></si>"
                + "<si><r><rPr><b/></rPr><t xml:space=\"preserve\">Ana </t></r><r><t>Ruiz</t></r><rPh sb=\"0\" eb=\"1\"><t>guía</t></rPh></si>")
            .Sheet(
                HeaderRow("TELÉFONO", "  contacto (nombre) ", "Entidad", "area", "Teléfono secundario", "Notas", "WhatsApp", "Cargo")
                + "<row r=\"2\"><c r=\"A2\"><v>3000000001</v></c><c r=\"B2\" t=\"s\"><v>1</v></c><c r=\"C2\" t=\"s\"><v>0</v></c>"
                + "<c r=\"D2\" t=\"str\"><f>A1&amp;\"x\"</f><v>Redes</v></c><c r=\"E2\"><v>3.000000001E9</v></c>"
                + "<c r=\"F2\" t=\"inlineStr\"><is><t>Línea 1_x000D_\nLínea 2 _x005F_x000D_</t></is></c><c r=\"G2\" t=\"b\"><v>1</v></c><c r=\"H2\" t=\"b\"><v>0</v></c></row>")
            .Build();

        var content = Read(file);

        var row = Assert.Single(content.Rows);
        Assert.Equal(2, row.Number);
        Assert.Equal("3000000001", row.Values[ContactField.PrimaryPhone]);
        Assert.Equal("3000000001", row.Values[ContactField.SecondaryPhone]);
        Assert.Equal("Acme", row.Values[ContactField.Customer]);
        Assert.Equal("Ana Ruiz", row.Values[ContactField.Name]);
        Assert.Equal("Redes", row.Values[ContactField.Area]);
        Assert.Equal("Línea 1\r\nLínea 2 _x000D_", row.Values[ContactField.Notes]);
        Assert.Equal("VERDADERO", row.Values[ContactField.WhatsApp]);
        Assert.Equal("FALSO", row.Values[ContactField.Position]);
        Assert.Empty(content.IgnoredColumns);
    }

    [Theory]
    [InlineData("573000000001", "573000000001")]
    [InlineData("5.73000000001E+11", "573000000001")]
    [InlineData("1234567.50", "1234567.5")]
    [InlineData("1E+300", "1E+300")]
    public void CA17_a_number_keeps_all_its_digits(string stored, string expected)
    {
        var file = new WorkbookBuilder().Sheet(HeaderRow("Cliente", "Contacto", "Teléfono") + $"<row r=\"2\"><c r=\"C2\"><v>{stored}</v></c></row>").Build();

        Assert.Equal(expected, Assert.Single(Read(file).Rows).Values[ContactField.PrimaryPhone]);
    }

    [Fact]
    public void Cells_and_rows_without_a_reference_are_consecutive()
    {
        var file = new WorkbookBuilder().Sheet(
            "<row><c t=\"inlineStr\"><is><t>Cliente</t></is></c><c t=\"inlineStr\"><is><t>Contacto</t></is></c></row>"
            + "<row><c t=\"inlineStr\"><is><t>Acme</t></is></c><c t=\"inlineStr\"><is><t>Ana</t></is></c></row>").Build();

        var row = Assert.Single(Read(file).Rows);

        Assert.Equal(2, row.Number);
        Assert.Equal(("Acme", "Ana"), (row.Values[ContactField.Customer], row.Values[ContactField.Name]));
    }

    [Fact]
    public void Empty_elements_do_not_hide_the_next_ones()
    {
        var file = new WorkbookBuilder()
            .SharedStrings("<si/><si><t/></si><si><t>Acme</t></si>")
            .Sheet(
                HeaderRow("Cargo", "Cliente", "Contacto", "Área")
                + "<row r=\"2\"/><row r=\"3\"><c r=\"A3\" s=\"1\"/><c r=\"B3\" t=\"s\"><v>2</v></c><c r=\"C3\" t=\"str\"><f>X()</f><v/></c><c r=\"D3\" t=\"s\"><v>0</v></c></row>")
            .Build();

        var row = Assert.Single(Read(file).Rows);

        Assert.Equal(3, row.Number);
        Assert.Equal([KeyValuePair.Create(ContactField.Customer, "Acme")], row.Values);
    }

    [Fact]
    public void CA17_the_template_round_trips()
    {
        var template = new OpenXmlContactWorkbook().CreateTemplate();

        Assert.Empty(Read(template).Rows);

        using var buffer = new MemoryStream();
        buffer.Write(template);
        using (var document = SpreadsheetDocument.Open(buffer, isEditable: true))
        {
            var workbook = document.WorkbookPart!;
            Assert.Equal("Contactos", Assert.Single(workbook.Workbook!.Descendants<Sheet>()).Name!.Value);
            var sheet = Assert.Single(workbook.WorksheetParts).Worksheet!;

            // The phones and the WhatsApp columns are text, so Excel does not change the numbers that are typed.
            var formats = workbook.WorkbookStylesPart!.Stylesheet!.CellFormats!.Elements<CellFormat>().ToList();
            var fonts = workbook.WorkbookStylesPart.Stylesheet.Fonts!.Elements<Font>().ToList();
            var textColumns = sheet.Descendants<Column>()
                .Where(column => column.Style is not null && formats[(int)column.Style.Value].NumberFormatId?.Value == 49)
                .SelectMany(column => Enumerable.Range((int)column.Min!.Value, (int)(column.Max!.Value - column.Min.Value + 1)));
            Assert.Equal([6, 7, 8], textColumns.Order());

            var headers = sheet.Descendants<Cell>().ToList();
            Assert.Equal(Enum.GetValues<ContactField>().Select(ContactColumns.TemplateHeader), headers.Select(cell => cell.InnerText));
            Assert.All(headers, cell => Assert.NotNull(fonts[(int)formats[(int)cell.StyleIndex!.Value].FontId!.Value].Bold));

            sheet.GetFirstChild<SheetData>()!.AppendChild(new Row(
                Enum.GetValues<ContactField>().Select(field => new Cell(new InlineString(new Text($"dato {field}"))) { DataType = CellValues.InlineString })));
        }

        var filled = Read(buffer.ToArray());

        Assert.Equal(Enum.GetValues<ContactField>().Select(field => $"dato {field}"), Enum.GetValues<ContactField>().Select(field => filled.Rows.Single().Values[field]));
        Assert.Empty(filled.IgnoredColumns);
    }

    [Fact]
    public void Reads_the_first_visible_sheet()
    {
        string Sheet(string customer) => HeaderRow(Headers) + WorkbookBuilder.Row(2, WorkbookBuilder.Text(0, 2, customer), WorkbookBuilder.Text(1, 2, "Ana"));
        var file = new WorkbookBuilder()
            .Sheet(Sheet("Oculta"), state: "hidden")
            .Sheet(Sheet("Muy oculta"), state: "veryHidden")
            .Sheet(Sheet("Visible"), state: "visible")
            .Sheet(Sheet("Otra"))
            .Build();

        Assert.Equal("Visible", Assert.Single(Read(file).Rows).Values[ContactField.Customer]);
    }

    [Fact]
    public void Row_numbers_are_the_ones_of_Excel()
    {
        var file = WorkbookBuilder.Of([null], Headers, ["Acme", "Ana"], [null], ["  ", ""], ["Acme", "Luis"]);

        Assert.Equal([3, 6], Read(file).Rows.Select(row => row.Number));
    }

    [Fact]
    public void An_error_cell_is_reported_for_its_field()
    {
        var file = new WorkbookBuilder().Sheet(
            HeaderRow("Cliente", "Contacto", "Correo", "Ciudad")
            + WorkbookBuilder.Row(2, WorkbookBuilder.Text(0, 2, "Acme"), WorkbookBuilder.Text(1, 2, "Ana"), "<c r=\"C2\" t=\"e\"><v>#N/A</v></c>", "<c r=\"D2\" t=\"e\"><v>#REF!</v></c>")).Build();

        var row = Assert.Single(Read(file).Rows);

        Assert.Equal([ContactField.Email], row.CellErrors);
        Assert.False(row.Values.ContainsKey(ContactField.Email));
    }

    [Fact]
    public void Formatted_empty_rows_do_not_count_and_an_unnamed_column_is_reported()
    {
        var empty = string.Concat(Enumerable.Range(4, 3_000).Select(row => $"<row r=\"{row}\" s=\"1\"><c r=\"A{row}\" s=\"1\"/><c r=\"B{row}\" s=\"1\"/></row>"));
        var file = new WorkbookBuilder().Sheet(
            HeaderRow("Cliente", "Contacto", "Ciudad")
            + WorkbookBuilder.Row(2, WorkbookBuilder.Text(0, 2, "Acme"), WorkbookBuilder.Text(1, 2, "Ana"), WorkbookBuilder.Text(3, 2, "sin título"))
            + WorkbookBuilder.Row(3, WorkbookBuilder.Text(0, 3, "Acme"), WorkbookBuilder.Text(1, 3, "Luis"))
            + empty).Build();

        var content = Read(file);

        Assert.Equal(2, content.Rows.Count);
        Assert.Equal(["Ciudad", "Columna D (sin encabezado)"], content.IgnoredColumns);
    }

    [Fact]
    public void An_email_that_is_not_a_valid_link_does_not_prevent_reading_the_file()
    {
        // Excel turns a typed email into a link, also when it is wrong.
        foreach (var target in new[] { "mailto:ana@acme.example; luis@acme.example", "mailto:ana@@acme.example", "http://", "mailto:ana ruiz@" })
        {
            var file = new WorkbookBuilder()
                .Sheet(HeaderRow(Headers) + WorkbookBuilder.Row(2, WorkbookBuilder.Text(0, 2, "Acme"), WorkbookBuilder.Text(1, 2, "Ana")))
                .Hyperlink(target)
                .Build();

            Assert.Single(Read(file).Rows);
        }
    }

    public static TheoryData<string, byte[]> UnreadableFiles()
    {
        var random = new byte[4_096];
        new Random(13).NextBytes(random);
        var sheet = new WorkbookBuilder().Sheet(HeaderRow(Headers)).Build();
        return new TheoryData<string, byte[]>
        {
            { "random bytes", random },
            { "empty", [] },
            { "protected or .xls", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, .. random] },
            { "another ZIP", WorkbookBuilder.Zip(("nota.txt", "hola")) },
            { "truncated", sheet[..(sheet.Length / 2)] },
            { "with macros", new WorkbookBuilder().Sheet(HeaderRow(Headers)).MacroEnabled().Build() },
            { "without sheets", new WorkbookBuilder().Build() },
            { "only hidden sheets", new WorkbookBuilder().Sheet(HeaderRow(Headers), state: "hidden").Build() },
            { "malformed XML", new WorkbookBuilder().RawSheet("<worksheet><sheetData>").Build() },
            { "missing shared text", new WorkbookBuilder().Sheet("<row r=\"1\"><c r=\"A1\" t=\"s\"><v>7</v></c></row>").Build() },
            { "impossible row", new WorkbookBuilder().Sheet("<row r=\"-4\"><c r=\"A1\"><v>7</v></c></row>").Build() },
            { "impossible column", new WorkbookBuilder().Sheet("<row r=\"1\"><c r=\"ZZZZZZZZZZ1\"><v>7</v></c></row>").Build() },
            { "too many parts", AddParts(new WorkbookBuilder().Sheet(HeaderRow(Headers)), 200).Build() },
        };
    }

    private static WorkbookBuilder AddParts(WorkbookBuilder builder, int count) =>
        Enumerable.Range(0, count).Aggregate(builder, (current, index) => current.Part($"xl/media/{index}.xml", "x"));

    [Theory]
    [MemberData(nameof(UnreadableFiles), DisableDiscoveryEnumeration = true)]
    public void CA18_unreadable_files_are_rejected_with_the_same_message(string description, byte[] file)
    {
        Assert.NotEmpty(description);
        Assert.Equal(Unreadable, Rejected(file));
    }

    [Fact]
    public void CA18_a_damaged_file_is_rejected_or_read_but_never_breaks()
    {
        var original = new WorkbookBuilder()
            .SharedStrings("<si><t>Acme</t></si>")
            .Sheet(HeaderRow(Headers) + "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>0</v></c><c r=\"B2\"><v>12</v></c></row>").Build();
        var random = new Random(2_013);
        for (var attempt = 0; attempt < 500; attempt++)
        {
            var damaged = (byte[])original.Clone();
            for (var change = 0; change < 1 + (attempt % 6); change++)
            {
                damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
            }

            var exception = Record.Exception(() => Read(damaged));

            Assert.True(exception is null || exception.GetType() == typeof(DomainException), $"Attempt {attempt}: {exception}");
        }
    }

    [Fact]
    public void CA18_more_than_2000_rows_are_rejected()
    {
        var file = WorkbookBuilder.Of([Headers, .. Enumerable.Range(1, 2_001).Select(index => new[] { "Acme", $"Persona {index}" })]);

        Assert.Equal("El archivo tiene más de 2000 filas con datos. Divídelo en varios.", Rejected(file));
    }

    [Fact]
    public void CA18_2000_rows_are_accepted()
    {
        var file = WorkbookBuilder.Of([Headers, .. Enumerable.Range(1, 2_000).Select(index => new[] { "Acme", $"Persona {index}" })]);

        Assert.Equal(2_000, Read(file).Rows.Count);
    }

    [Fact]
    public void CA18_a_part_that_expands_too_much_is_rejected()
    {
        var padding = new string(' ', 21_000_000);
        var sheet = new WorkbookBuilder().Sheet(HeaderRow(Headers) + padding).Build();
        var texts = new WorkbookBuilder().SharedStrings($"<si><t>Cliente</t></si>{padding}").Sheet("<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c></row>").Build();

        Assert.True(sheet.Length < 1_048_576 && texts.Length < 1_048_576);
        Assert.Equal(Unreadable, Rejected(sheet));
        Assert.Equal(Unreadable, Rejected(texts));
    }

    [Theory]
    [InlineData("[Content_Types].xml")]
    [InlineData("xl/_rels/workbook.xml.rels")]
    [InlineData("xl/worksheets/_rels/sheet1.xml.rels")]
    public void CA18_the_parts_that_the_library_reads_whole_cannot_expand_either(string path)
    {
        var file = new WorkbookBuilder().Sheet(HeaderRow(Headers)).Build();
        using var buffer = new MemoryStream();
        buffer.Write(file);
        using (var archive = new System.IO.Compression.ZipArchive(buffer, System.IO.Compression.ZipArchiveMode.Update, leaveOpen: true))
        {
            var content = "<x/>";
            if (archive.GetEntry(path) is { } entry)
            {
                using (var reader = new StreamReader(entry.Open()))
                {
                    content = reader.ReadToEnd();
                }

                entry.Delete();
            }

            using var writer = new StreamWriter(archive.CreateEntry(path).Open());
            writer.Write(content);
            writer.Write(new string(' ', 30_000_000));
        }

        Assert.Equal(Unreadable, Rejected(buffer.ToArray()));
    }

    /// <summary>Small files that once took minutes or gigabytes (security review of SPEC-0013). Each one must end at once.</summary>
    public static TheoryData<string, byte[]> HostileFiles()
    {
        static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));
        static string Shared(int cells) => $"<row>{Repeat("<c r=\"A1\" t=\"s\"><v>0</v></c>", cells)}</row>";
        return new TheoryData<string, byte[]>
        {
            { "a huge shared text in many headers", new WorkbookBuilder().SharedStrings($"<si><t>{new string('a', 15_000_000)}</t></si>").Sheet(Shared(500_000)).Build() },
            { "a huge blank shared text in many cells", new WorkbookBuilder().SharedStrings($"<si><t xml:space=\"preserve\">{new string(' ', 15_000_000)}</t></si>").Sheet(Shared(500_000)).Build() },
            { "more cells in a row than columns", new WorkbookBuilder().SharedStrings($"<si><t>{new string('a', 32_000)}</t></si>").Sheet(Shared(500_000)).Build() },
            { "nested elements in the sheet", new WorkbookBuilder().Sheet($"<row>{Repeat("<a>", 2_500_000)}{Repeat("</a>", 2_500_000)}</row>").Build() },
            { "nested elements without an end", new WorkbookBuilder().RawSheet($"<worksheet><sheetData><row>{Repeat("<a>", 6_000_000)}").Build() },
            { "nested elements in the shared texts", new WorkbookBuilder().SharedStrings(Repeat("<a>", 2_500_000) + Repeat("</a>", 2_500_000)).Sheet(HeaderRow(Headers)).Build() },
            { "relations split into pieces", new WorkbookBuilder().Sheet(HeaderRow(Headers)).Part("xl/worksheets/_rels/sheet1.xml.rels/[0].last.piece", "<x/>").Build() },
            { "relations that are big only together", AddRelations(new WorkbookBuilder().Sheet(HeaderRow(Headers)), 50).Build() },
        };
    }

    private static WorkbookBuilder AddRelations(WorkbookBuilder builder, int count) =>
        Enumerable.Range(0, count).Aggregate(builder, (current, index) => current.Part($"xl/media/_rels/{index}.xml.rels", $"<x>{new string(' ', 100_000)}</x>"));

    [Theory]
    [MemberData(nameof(HostileFiles), DisableDiscoveryEnumeration = true)]
    public void CA18_a_small_hostile_file_neither_takes_the_processor_nor_the_memory(string description, byte[] file)
    {
        Assert.True(file.Length < 1_048_576, description);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var before = GC.GetAllocatedBytesForCurrentThread();

        var exception = Assert.Throws<DomainException>(() => new OpenXmlContactWorkbook().Read(new MemoryStream(file), limit.Token));

        Assert.Equal(Unreadable, exception.Message);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 400_000_000);
    }

    [Fact]
    public void A_cell_with_as_much_text_as_Excel_admits_is_read()
    {
        var notes = new string('a', 32_767);

        var content = Read(WorkbookBuilder.Of(["Cliente", "Contacto", "Notas"], ["Acme", "Ana", notes]));

        Assert.Equal(notes, Assert.Single(content.Rows).Values[ContactField.Notes]);
    }

    [Fact]
    public void A_row_with_data_only_in_ignored_columns_is_not_a_contact()
    {
        var numbered = Enumerable.Range(1, 2_100).Select(index => new string?[] { null, null, $"{index}" });

        var content = Read(WorkbookBuilder.Of([["Cliente", "Contacto", "N.º"], ["Acme", "Ana", "0"], .. numbered]));

        Assert.Single(content.Rows);
        Assert.Equal(["N.º"], content.IgnoredColumns);
    }

    [Fact]
    public void CA18_a_text_repeated_in_every_row_cannot_multiply_the_size_of_the_result()
    {
        // One text of 30 000 characters that 2 000 rows use: 10 KB of file that would answer with 60 MB.
        var rows = string.Concat(Enumerable.Range(2, 2_000).Select(row => $"<row r=\"{row.ToString(CultureInfo.InvariantCulture)}\"><c r=\"A{row}\" t=\"s\"><v>0</v></c></row>"));
        var file = new WorkbookBuilder().SharedStrings($"<si><t>{new string('a', 30_000)}</t></si>").Sheet(HeaderRow(Headers) + rows).Build();

        Assert.Equal("El archivo tiene demasiado texto. Divídelo en varios.", Rejected(file));
    }

    [Fact]
    public void CA18_a_document_type_definition_is_rejected()
    {
        var file = new WorkbookBuilder().RawSheet(
            "<!DOCTYPE worksheet [<!ENTITY a \"Cliente\">]><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>"
            + "<row r=\"1\"><c r=\"A1\" t=\"inlineStr\"><is><t>&a;</t></is></c></row></sheetData></worksheet>").Build();

        Assert.Equal(Unreadable, Rejected(file));
    }

    [Fact]
    public void A_missing_or_repeated_column_is_named_in_the_message()
    {
        Assert.Equal(
            "Falta la columna «Cliente». Los encabezados deben estar en la primera fila con datos.", Rejected(WorkbookBuilder.Of(["Contacto", "Cargo"], ["Ana", "Jefa"])));
        Assert.Equal(
            "Falta la columna «Contacto». Los encabezados deben estar en la primera fila con datos.", Rejected(WorkbookBuilder.Of(["Cliente"], ["Acme"])));
        Assert.Equal(
            "Las columnas «Correo» y «Correo electrónico» son el mismo dato. Deja solo una.",
            Rejected(WorkbookBuilder.Of(["Cliente", "Contacto", "Correo", "Correo electrónico"], ["Acme", "Ana"])));
        Assert.Equal("El archivo no tiene datos.", Rejected(WorkbookBuilder.Of(new string?[] { null })));
    }

    [Fact]
    public void A_cancelled_request_stops_the_reading()
    {
        using var stream = new MemoryStream(WorkbookBuilder.Of(Headers, ["Acme", "Ana"]));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.Throws<OperationCanceledException>(() => new OpenXmlContactWorkbook().Read(stream, cancelled.Token));
    }
}
