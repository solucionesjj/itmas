using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Itmas3.Application.Contacts;
using Itmas3.Infrastructure.Persistence;
using Itmas3.IntegrationTests.Api.Agenda;
using Itmas3.IntegrationTests.Infrastructure;
using Itmas3.UnitTests.Infrastructure.Contacts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Itmas3.IntegrationTests.Api.Contacts;

/// <summary>SPEC-0013 CA-13 to CA-19 through the real API and PostgreSQL, with generated .xlsx files.</summary>
public sealed class ContactImportTests(PostgreSqlFixture database) : ContactsTestBase(database)
{
    private static readonly string[] Headers = ["Cliente", "Contacto", "Cargo", "Área", "Correo", "Teléfono", "Teléfono secundario", "WhatsApp", "Notas"];

    private static Task<HttpResponseMessage> ImportAsync(HttpClient client, byte[] file, bool dryRun = false, string contentType = WorkbookBuilder.ContentType)
    {
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return client.PostAsync(Url($"/api/v1/contact-imports{(dryRun ? "?dryRun=true" : string.Empty)}"), content, Ct);
    }

    private static async Task<JsonElement> ImportedAsync(HttpClient client, byte[] file, bool dryRun = false)
    {
        var response = await ImportAsync(client, file, dryRun);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await ReadJsonAsync(response);
    }

    private static (int New, int Existing, int Repeated, int Invalid) Counts(JsonElement result)
    {
        var counts = result.GetProperty("counts");
        return (counts.GetProperty("new").GetInt32(), counts.GetProperty("existing").GetInt32(), counts.GetProperty("repeated").GetInt32(), counts.GetProperty("invalid").GetInt32());
    }

    private static List<string?> Texts(JsonElement list) => [.. list.EnumerateArray().Select(item => item.GetString())];

    /// <summary>One existing contact with another phone, one new of that customer, one new of a new customer, one repeated and two invalid.</summary>
    private static byte[] MixedFile(string existing, string created, string area = "redes") => WorkbookBuilder.Of(
        [.. Headers, "Ciudad"],
        [existing.ToUpperInvariant(), "ana ruíz", null, null, null, "300 000 0099", null, null, null, "Cali"],
        [existing, "Luis Mora", "Jefe", area, "LUIS@acme.example", "3000000002"],
        [created, "Eva Díaz"],
        [created, "EVA DIAZ", null, null, null, "3000000003"],
        [existing, "Mal Correo", null, null, "no es un correo"],
        [existing, null, null, null, "sin.nombre@acme.example"]);

    [Fact]
    public async Task RF16_every_datum_of_a_row_is_shown_saved_and_compared_in_its_place()
    {
        var client = await AdminAsync();
        var customer = $"Cliente {Suffix()}";
        var file = WorkbookBuilder.Of(Headers, [customer, .. EveryDatum.Values]);

        var preview = Assert.Single((await ImportedAsync(client, file, dryRun: true)).GetProperty("rows").EnumerateArray());
        Assert.Equal((customer, "new"), (preview.GetProperty("customer").GetString(), preview.GetProperty("status").GetString()));
        Assert.Equal(EveryDatum, DataOf(preview)!);

        await ImportedAsync(client, file);
        var contacts = await ReadJsonAsync(await client.GetAsync(Url($"/api/v1/contacts?search={Query(customer)}"), Ct));
        Assert.Equal(EveryDatum, DataOf(Assert.Single(contacts.GetProperty("items").EnumerateArray()))!);

        var same = Assert.Single((await ImportedAsync(client, file, dryRun: true)).GetProperty("rows").EnumerateArray());
        Assert.Equal("existing", same.GetProperty("status").GetString());
        Assert.Empty(Texts(same.GetProperty("differentFields")));

        var others = WorkbookBuilder.Of(
            Headers, [customer, "Ana Ruiz", "Directora", "Compras", "otra@a.example", "300 000 0003", "300 000 0004", "otra.ana", "Siempre"]);
        var different = Assert.Single((await ImportedAsync(client, others, dryRun: true)).GetProperty("rows").EnumerateArray());
        Assert.Equal(EveryDatum.Keys.Skip(1), Texts(different.GetProperty("differentFields")));
    }

    [Fact]
    public async Task CA13_the_preview_classifies_every_row_and_saves_nothing()
    {
        var client = await AdminAsync();
        var (existing, created) = ($"Existente {Suffix()}", $"Nuevo {Suffix()}");
        var customerId = await CreateCustomerAsync(client, existing);
        await CreateContactAsync(client, customerId, "Ana Ruiz", area: "Redes", primaryPhone: "3000000001");

        var result = await ImportedAsync(client, MixedFile(existing, created), dryRun: true);

        Assert.True(result.GetProperty("dryRun").GetBoolean());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("importId").ValueKind);
        Assert.Equal((2, 1, 1, 2), Counts(result));
        Assert.Equal([created], Texts(result.GetProperty("newCustomers")));
        Assert.Equal(["Ciudad"], Texts(result.GetProperty("ignoredColumns")));

        var rows = result.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal([2, 3, 4, 5, 6, 7], rows.Select(row => row.GetProperty("row").GetInt32()));
        Assert.Equal(["existing", "new", "new", "repeated", "invalid", "invalid"], rows.Select(row => row.GetProperty("status").GetString()));
        Assert.Equal(["primaryPhone"], Texts(rows[0].GetProperty("differentFields")));
        Assert.Equal(["primaryPhone"], Texts(rows[3].GetProperty("differentFields")));
        Assert.Equal("ana ruíz", rows[0].GetProperty("name").GetString());
        Assert.Equal("LUIS@acme.example", rows[1].GetProperty("email").GetString());
        Assert.False(rows[1].GetProperty("withoutContactData").GetBoolean());
        Assert.True(rows[2].GetProperty("withoutContactData").GetBoolean());
        Assert.False(rows[2].GetProperty("possibleDuplicate").GetBoolean());
        Assert.Equal("no es un correo", rows[4].GetProperty("email").GetString());
        Assert.NotEmpty(Texts(rows[4].GetProperty("messages")));
        Assert.Equal(JsonValueKind.Null, rows[5].GetProperty("name").ValueKind);
        Assert.NotEmpty(Texts(rows[5].GetProperty("messages")));

        Assert.Equal(["Ana Ruiz"], await NamesAsync(client, customerId));
        Assert.Empty((await ReadJsonAsync(await client.GetAsync(Url($"/api/v1/customers?search={Query(created)}"), Ct))).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task CA14_CA15_confirming_saves_the_new_ones_changes_nothing_that_existed_and_repeating_it_adds_nothing()
    {
        var client = await AdminAsync();
        var (existing, created) = ($"Existente {Suffix()}", $"Nuevo {Suffix()}");
        var area = $"Redes {Suffix()}"; // an area of its own: the spelling of an area is the one that everybody uses
        var customerId = await CreateCustomerAsync(client, existing);
        var before = await CreateContactAsync(client, customerId, "Ana Ruiz", area: area, primaryPhone: "3000000001");

        var result = await ImportedAsync(client, MixedFile(existing, created, area.ToLowerInvariant()));

        Assert.False(result.GetProperty("dryRun").GetBoolean());
        Assert.NotEqual(Guid.Empty, result.GetProperty("importId").GetGuid());
        Assert.Equal((2, 1, 1, 2), Counts(result));
        var saved = await ListAsync(client, customerId);
        Assert.Equal(["Ana Ruiz", "Luis Mora"], saved.Select(contact => contact.GetProperty("name").GetString()).Order(StringComparer.Ordinal));
        Assert.Equal(before.GetRawText(), saved.Single(contact => contact.GetProperty("name").GetString() == "Ana Ruiz").GetRawText());
        var luis = saved.Single(contact => contact.GetProperty("name").GetString() == "Luis Mora");
        Assert.Equal("luis@acme.example", luis.GetProperty("email").GetString());
        Assert.Equal(area, luis.GetProperty("area").GetString());

        Assert.Equal((0, 3, 1, 2), Counts(await ImportedAsync(client, MixedFile(existing, created, area.ToLowerInvariant()))));
        Assert.Equal(2, (await ListAsync(client, customerId)).Count);
    }

    [Fact]
    public async Task RF18_the_file_is_checked_again_when_it_is_confirmed()
    {
        var client = await AdminAsync();
        var customer = $"Cliente {Suffix()}";
        var customerId = await CreateCustomerAsync(client, customer);
        var file = WorkbookBuilder.Of(Headers, [customer, "Ana Ruiz", null, null, null, "3000000001"], [customer, "Luis Mora", null, null, null, "3000000002"]);
        Assert.Equal((2, 0, 0, 0), Counts(await ImportedAsync(client, file, dryRun: true)));

        // Somebody creates one of them between the preview and the confirmation.
        await CreateContactAsync(client, customerId, "ANA RUÍZ", primaryPhone: "3000000009");

        Assert.Equal((1, 1, 0, 0), Counts(await ImportedAsync(client, file)));
        Assert.Equal(["ANA RUÍZ", "Luis Mora"], (await NamesAsync(client, customerId)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task CA16_possible_duplicates_by_email_are_flagged_but_imported()
    {
        var client = await AdminAsync();
        var customer = $"Cliente {Suffix()}";
        var customerId = await CreateCustomerAsync(client, customer);
        await CreateContactAsync(client, customerId, "Ana Ruiz", email: "ana@acme.example");

        var result = await ImportedAsync(client, WorkbookBuilder.Of(
            Headers,
            [customer, "Ana María Ruiz", null, null, "ANA@acme.example"],
            [customer, "Otra Persona", null, null, "otra@acme.example"]));

        Assert.Equal([true, false], result.GetProperty("rows").EnumerateArray().Select(row => row.GetProperty("possibleDuplicate").GetBoolean()));
        Assert.Equal(3, (await ListAsync(client, customerId)).Count);
    }

    [Fact]
    public async Task CA17_the_template_can_be_downloaded_and_imported_without_rows()
    {
        var client = await AdminAsync();

        var response = await client.GetAsync(Url("/api/v1/contact-imports/template"), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(WorkbookBuilder.ContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("plantilla-contactos.xlsx", response.Content.Headers.ContentDisposition?.FileName);
        var result = await ImportedAsync(client, await response.Content.ReadAsByteArrayAsync(Ct), dryRun: true);
        Assert.Equal((0, 0, 0, 0), Counts(result));
        Assert.Empty(result.GetProperty("rows").EnumerateArray());
    }

    [Fact]
    public async Task CA18_a_file_that_cannot_be_read_is_422_with_its_message()
    {
        var client = await AdminAsync();

        var response = await ImportAsync(client, [1, 2, 3], dryRun: true);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("No se pudo leer el archivo. Guárdalo como libro de Excel (.xlsx) sin contraseña.", await DetailAsync(response));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CA18_a_body_over_1_MB_is_413(bool knownLength)
    {
        var client = await AdminAsync();
        var bytes = new byte[1_048_577];
        using HttpContent content = knownLength ? new ByteArrayContent(bytes) : new StreamContent(new UnknownLengthStream(bytes));
        content.Headers.ContentType = new MediaTypeHeaderValue(WorkbookBuilder.ContentType);

        var response = await client.PostAsync(Url("/api/v1/contact-imports?dryRun=true"), content, Ct);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task CA18_a_body_of_exactly_1_MB_is_read()
    {
        var response = await ImportAsync(await AdminAsync(), new byte[1_048_576], dryRun: true);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("application/vnd.ms-excel")]
    [InlineData("application/octet-stream")]
    public async Task CA18_another_content_type_is_415(string contentType)
    {
        var response = await ImportAsync(await AdminAsync(), WorkbookBuilder.Of(Headers), dryRun: true, contentType);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task CA19_the_import_event_has_counts_and_no_contents()
    {
        var client = await AdminAsync();
        var (existing, created) = ($"Existente {Suffix()}", $"Nuevo {Suffix()}");
        var customerId = await CreateCustomerAsync(client, existing);
        await CreateContactAsync(client, customerId, "Ana Ruiz");

        var importId = (await ImportedAsync(client, MixedFile(existing, created))).GetProperty("importId").GetGuid();

        var completed = Assert.Single(await AuditAsync(importId));
        Assert.Equal(ContactAuditActions.ImportCompleted, completed.Action);
        Assert.NotNull(completed.ActorUserId);
        var after = Parse(completed.After);
        Assert.Equal(
            [("existing", 1), ("invalid", 2), ("new", 2), ("newCustomers", 1), ("repeated", 1)],
            after.EnumerateObject().Select(property => (property.Name, property.Value.GetInt32())).Order());

        // Each contact and customer that it created has its own event, linked to the import.
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var marker = importId.ToString();
        var events = (await db.AuditEvents.AsNoTracking().Where(entry => entry.ActorUserId == completed.ActorUserId && entry.After != null).ToListAsync(Ct))
            .Where(entry => entry.Id != completed.Id && entry.After!.Contains(marker, StringComparison.Ordinal)).Select(entry => entry.Action).Order().ToList();
        Assert.Equal([ContactAuditActions.ContactCreated, ContactAuditActions.ContactCreated, ContactAuditActions.CustomerCreated], events);
    }

    [Fact]
    public async Task CA19_a_preview_leaves_no_event()
    {
        var client = await AdminAsync();
        var customer = $"Cliente {Suffix()}";

        await ImportedAsync(client, WorkbookBuilder.Of(Headers, [customer, "Ana"]), dryRun: true);

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.DoesNotContain(await db.AuditEvents.AsNoTracking().Select(entry => entry.After).ToListAsync(Ct), after => after?.Contains(customer, StringComparison.Ordinal) == true);
    }

    [Fact]
    public async Task Text_that_is_not_valid_Unicode_is_an_error_of_its_row()
    {
        var client = await AdminAsync();
        var customer = $"Cliente {Suffix()}";

        var result = await ImportedAsync(client, WorkbookBuilder.Of(Headers, [customer, "Ana_xD800_"], [customer, "Luis_x0000_"], [customer, "Eva_xD83D__xDE00_"]));

        Assert.Equal(["invalid", "invalid", "new"], result.GetProperty("rows").EnumerateArray().Select(row => row.GetProperty("status").GetString()));
    }

    [Theory]
    [InlineData("_x0000_", "Redes")]
    [InlineData("_xD800_", "Redes")]
    [InlineData("", "Redes_x0000_")]
    [InlineData("", "Redes_xD800_")]
    public async Task Text_that_the_database_rejects_in_the_customer_or_the_area_is_an_error_of_its_row(string afterCustomer, string area)
    {
        var client = await AdminAsync();
        var customer = $"Cliente {Suffix()}";

        var result = await ImportedAsync(client, WorkbookBuilder.Of(["Cliente", "Contacto", "Área"], [customer + afterCustomer, "Ana", area], [customer, "Luis", "Redes"]));

        Assert.Equal(["invalid", "new"], result.GetProperty("rows").EnumerateArray().Select(row => row.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task RNF4_an_import_logs_no_contact_data()
    {
        var logs = new CapturingLoggerProvider();
        await using var app = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Logging:LogLevel:Default", "Trace");
            builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware", "Trace");
            builder.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(logs));
        });
        var user = await Factory.CreateUserAsync(false, ContactPermissions.Read, ContactPermissions.Manage);
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.UserHeader, user.Id.ToString());
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.StampHeader, user.SecurityStamp);
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.NameHeader, user.DisplayName);
        client.DefaultRequestHeaders.Add("X-CSRF", "1");
        var customer = $"Reservado {Suffix()}";
        var file = WorkbookBuilder.Of(
            Headers,
            [customer, "Persona Confidencial", null, null, "correo-malo-confidencial"],
            [customer, "Persona Confidencial", null, null, "confidencial@acme.example", "3000009977", null, null, "nota confidencial"]);

        await ImportedAsync(client, file, dryRun: true);
        await ImportedAsync(client, file);
        await ImportAsync(client, [.. file[..(file.Length / 2)]]);
        await client.GetAsync(Url("/api/v1/contacts?search=confidencial"), Ct);

        Assert.NotEmpty(logs.Lines);
        foreach (var secret in new[] { customer, "confidencial", "3000009977" })
        {
            Assert.DoesNotContain(logs.Lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>A body sent in chunks, without <c>Content-Length</c>.</summary>
    private sealed class UnknownLengthStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}
