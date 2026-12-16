using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using Itmas3.IntegrationTests.Infrastructure;
using Itmas3.UnitTests.Infrastructure.Contacts;
using Npgsql;

namespace Itmas3.IntegrationTests.Api.Contacts;

/// <summary>
/// SPEC-0013 CA-21: with 500 customers and 10 000 contacts, each search, filter and list of areas answers in less than 500 ms
/// (median of three runs after a warm-up), and importing 2 000 new rows takes less than 15 s. The contacts are inserted with
/// constant SQL. Runs alone, after the parallel classes (<see cref="PerformanceCollection"/>).
/// </summary>
[Collection(nameof(PerformanceCollection))]
public sealed class ContactsPerformanceTests(PostgreSqlFixture database) : ContactsTestBase(database)
{
    private const int TotalCustomers = 500;
    private const int TotalContacts = 10_000;

    private static readonly TimeSpan QueryLimit = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan ImportLimit = TimeSpan.FromSeconds(15);

    private async Task<Guid> SeedAsync(string token)
    {
        await using var connection = new NpgsqlConnection(Database.AdminConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO app.customers (id, name, name_key, created_at, updated_at, revision)
            SELECT gen_random_uuid(), 'Cliente ' || @token || ' ' || n, 'cliente' || @token || n, now(), now(), 1 FROM generate_series(1, @customers) AS n;
            INSERT INTO app.contacts (id, customer_id, name, name_key, position, area, area_key, email, primary_phone, notes, search_text, created_at, updated_at, revision)
            SELECT gen_random_uuid(), c.id, 'Persona ' || n, 'persona' || n, 'Analista', 'Área ' || (n % 40), 'area' || (n % 40),
                   'persona' || n || '@acme.example', '300 ' || (1000000 + n), repeat('Nota de prueba. ', 60),
                   'persona ' || n || ' analista area ' || (n % 40) || ' persona' || n || '@acme.example 300' || (1000000 + n) || ' ' || repeat('nota de prueba. ', 60), now(), now(), 1
            FROM generate_series(1, @contacts) AS n
            JOIN app.customers c ON c.name_key = 'cliente' || @token || (1 + n % @customers);
            SELECT id FROM app.customers WHERE name_key = 'cliente' || @token || '7';
            """,
            connection);
        command.Parameters.AddWithValue("token", token);
        command.Parameters.AddWithValue("customers", TotalCustomers);
        command.Parameters.AddWithValue("contacts", TotalContacts);
        return (Guid)(await command.ExecuteScalarAsync(Ct))!;
    }

    private static async Task<TimeSpan> MedianAsync(HttpClient client, string path)
    {
        var uri = Url(path);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(uri, Ct)).StatusCode); // warm-up (JIT, plans, caches)
        var runs = new List<TimeSpan>();
        for (var run = 0; run < 3; run++)
        {
            var watch = Stopwatch.StartNew();
            var response = await client.GetAsync(uri, Ct);
            await response.Content.ReadAsStringAsync(Ct);
            watch.Stop();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            runs.Add(watch.Elapsed);
        }

        return runs.Order().ElementAt(1);
    }

    [Fact]
    public async Task CA21_queries_take_less_than_500_ms_and_an_import_of_2000_rows_less_than_15_s()
    {
        var client = await AdminAsync();
        var token = Suffix();
        var customerId = await SeedAsync(token);
        Assert.Equal(20, (await ListAsync(client, customerId)).Count);

        foreach (var path in new[]
        {
            "/api/v1/contacts?pageSize=100",
            "/api/v1/contacts?search=persona%20999",
            "/api/v1/contacts?search=1009999",
            $"/api/v1/contacts?search={token}",
            "/api/v1/contacts?search=no-existe",
            $"/api/v1/contacts?customerId={customerId}",
            $"/api/v1/contacts?area={Query("Área 7")}&sort=-name",
            "/api/v1/contacts?withoutArea=true",
            "/api/v1/contacts?pageSize=100&page=100",
            "/api/v1/contact-areas",
            $"/api/v1/contact-areas?customerId={customerId}",
            $"/api/v1/customers?search={token}&pageSize=100",
        })
        {
            var median = await MedianAsync(client, path);
            Assert.True(median < QueryLimit, $"{path}: {median.TotalMilliseconds:F0} ms");
        }

        // 2 000 new contacts in 500 customers: half of them exist.
        var file = WorkbookBuilder.Of(
        [
            ["Cliente", "Contacto", "Cargo", "Área", "Correo", "Teléfono"],
            .. Enumerable.Range(0, 2_000).Select(index => new[]
            {
                $"{(index % 2 == 0 ? "Cliente" : "Importado")} {token} {1 + (index % 500)}", $"Importada {index}", "Analista", $"Área {index % 40}", $"importada{index}@acme.example", $"310{1_000_000 + index}",
            }),
        ]);
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue(WorkbookBuilder.ContentType);
        var watch = Stopwatch.StartNew();
        var response = await client.PostAsync(Url("/api/v1/contact-imports"), content, Ct);
        watch.Stop();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2_000, (await ReadJsonAsync(response)).GetProperty("counts").GetProperty("new").GetInt32());
        Assert.True(watch.Elapsed < ImportLimit, $"import: {watch.Elapsed.TotalSeconds:F1} s");
    }
}
