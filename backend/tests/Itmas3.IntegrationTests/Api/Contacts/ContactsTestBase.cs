using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Itmas3.Application.Contacts;
using Itmas3.Infrastructure.Persistence;
using Itmas3.Infrastructure.Persistence.Records;
using Itmas3.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Itmas3.IntegrationTests.Api.Contacts;

/// <summary>
/// Helpers of the SPEC-0013 acceptance tests. The database is shared by the whole run: the names of the customers carry a unique
/// suffix and the assertions filter by customer.
/// </summary>
public abstract class ContactsTestBase(PostgreSqlFixture database) : ApiTestBase(database)
{
    protected static readonly Uri Contacts = Url("/api/v1/contacts");
    protected static readonly Uri Customers = Url("/api/v1/customers");

    protected static Uri Url(string path) => new(path, UriKind.Relative);

    protected static Uri ContactUrl(Guid id) => Url($"/api/v1/contacts/{id}");

    protected static Uri CustomerUrl(Guid id) => Url($"/api/v1/customers/{id}");

    protected static string Query(string value) => Uri.EscapeDataString(value);

    protected static string Suffix() => Guid.NewGuid().ToString("N")[..8];

    protected Task<HttpClient> AdminAsync() => Factory.CreateAuthenticatedClientAsync(false, ContactPermissions.Read, ContactPermissions.Manage);

    protected static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    /// <summary>Creates a customer named exactly <paramref name="name"/> and returns its identifier (asserting 201).</summary>
    protected static async Task<Guid> CreateCustomerAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync(Customers, new { name }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
    }

    /// <summary>Creates a contact and returns its JSON (asserting 201).</summary>
    protected static async Task<JsonElement> CreateContactAsync(
        HttpClient client, Guid customerId, string name, string? area = null, string? email = null, string? primaryPhone = null, string? secondaryPhone = null, string? notes = null)
    {
        var response = await client.PostAsJsonAsync(Contacts, new { customerId, name, area, email, primaryPhone, secondaryPhone, notes }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    /// <summary>The contacts of a customer that meet the rest of the query (<c>&amp;search=…</c>).</summary>
    protected static async Task<List<JsonElement>> ListAsync(HttpClient client, Guid customerId, string query = "")
    {
        var response = await client.GetAsync(Url($"/api/v1/contacts?pageSize=100&customerId={customerId}{query}"), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await ReadJsonAsync(response)).GetProperty("items").EnumerateArray()];
    }

    protected static async Task<List<string>> NamesAsync(HttpClient client, Guid customerId, string query = "") =>
        [.. (await ListAsync(client, customerId, query)).Select(item => item.GetProperty("name").GetString()!)];

    /// <summary>A different value for every datum of a contact, so that one in the place of another is noticed.</summary>
    protected static readonly IReadOnlyDictionary<string, string> EveryDatum = new Dictionary<string, string>
    {
        ["name"] = "Ana Ruiz", ["position"] = "Jefa", ["area"] = "Área de prueba completa", ["email"] = "ana@a.example", ["primaryPhone"] = "300 000 0001",
        ["secondaryPhone"] = "300 000 0002", ["whatsApp"] = "ana.ruiz", ["notes"] = "Solo de noche",
    };

    /// <summary>The data of a contact of the API, with the keys of <see cref="EveryDatum"/>.</summary>
    protected static Dictionary<string, string?> DataOf(JsonElement contact) => EveryDatum.Keys.ToDictionary(
        key => key,
        key => contact.GetProperty(key) is { ValueKind: JsonValueKind.Object } phone ? phone.GetProperty("number").GetString() : contact.GetProperty(key).GetString());

    protected static HttpRequestMessage WithIfMatch(HttpMethod method, Uri uri, object body, int? revision)
    {
        var request = new HttpRequestMessage(method, uri) { Content = JsonContent.Create(body) };
        if (revision is { } value)
        {
            request.Headers.TryAddWithoutValidation("If-Match", $"\"{value}\"");
        }

        return request;
    }

    protected static Task<HttpResponseMessage> PutAsync(HttpClient client, Uri uri, object body, int? revision) =>
        client.SendAsync(WithIfMatch(HttpMethod.Put, uri, body, revision), Ct);

    protected static Task<HttpResponseMessage> MergeAsync(HttpClient client, Guid source, Guid target, int? revision = 1, bool dryRun = false) =>
        client.SendAsync(
            WithIfMatch(HttpMethod.Post, Url($"/api/v1/customers/{source}/merge{(dryRun ? "?dryRun=true" : string.Empty)}"), new { targetCustomerId = target }, revision), Ct);

    protected static async Task<string> DetailAsync(HttpResponseMessage response)
    {
        var json = await ReadJsonAsync(response);
        return json.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String ? detail.GetString()! : string.Empty;
    }

    /// <summary>The audit events of a contact, a customer or an import, from the oldest to the newest.</summary>
    protected async Task<List<AuditEventRecord>> AuditAsync(Guid resourceId)
    {
        var id = resourceId.ToString();
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AuditEvents.AsNoTracking().Where(entry => entry.ResourceId == id).OrderBy(entry => entry.OccurredAt).ThenBy(entry => entry.Id).ToListAsync(Ct);
    }

    protected static JsonElement Parse(string? json) => JsonSerializer.Deserialize<JsonElement>(json!);
}
