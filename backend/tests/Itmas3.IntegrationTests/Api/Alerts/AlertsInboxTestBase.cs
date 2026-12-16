using System.Net.Http.Json;
using System.Text.Json;
using Itmas3.IntegrationTests.Infrastructure;

namespace Itmas3.IntegrationTests.Api.Alerts;

/// <summary>Base of the tests of the alert inbox: an empty alerts table, users with the permissions of the test sources and JSON helpers.</summary>
public abstract class AlertsInboxTestBase(PostgreSqlFixture database) : AlertsTestBase(database), IAsyncLifetime
{
    protected const string TestRead = "alerts.test.read";
    protected const string OtherRead = "alerts.other.read";

    protected static Uri Url(string path) => new(path, UriKind.Relative);

    public async ValueTask InitializeAsync() => await ClearAlertsAsync();

    protected async Task<(TestUser User, HttpClient Client)> UserAsync(params string[] permissions)
    {
        var user = await Factory.CreateUserAsync(false, permissions);
        return (user, Factory.CreateClientFor(user));
    }

    protected static async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(Url(path), Ct);
        response.EnsureSuccessStatusCode();
        return await ReadJsonAsync(response);
    }

    protected static async Task<List<Guid>> IdsAsync(HttpClient client, string query) =>
        [.. (await GetAsync(client, $"/api/v1/alerts{query}")).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())];

    protected static async Task<int> CountAsync(HttpClient client) =>
        (await GetAsync(client, "/api/v1/alerts/unread-count")).GetProperty("count").GetInt32();

    protected static Task<HttpResponseMessage> PutReadAsync(HttpClient client, Guid id) =>
        client.PutAsync(Url($"/api/v1/alerts/{id}/read"), null, Ct);

    protected static async Task<int> ReadAllAsync(HttpClient client, object? body = null)
    {
        var response = await client.PostAsJsonAsync(Url("/api/v1/alerts/read-all"), body ?? new { }, Ct);
        response.EnsureSuccessStatusCode();
        return (await ReadJsonAsync(response)).GetProperty("marked").GetInt32();
    }
}
