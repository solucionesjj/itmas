using System.Net;
using Itmas3.IntegrationTests.Infrastructure;

namespace Itmas3.IntegrationTests.Api.Alerts;

/// <summary>SPEC-0012 CA-12: without a session the six endpoints answer 401.</summary>
public sealed class AlertsAuthorizationTests(PostgreSqlFixture database) : AlertsTestBase(database)
{
    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", "/api/v1/alerts" },
        { "GET", "/api/v1/alerts/unread-count" },
        { "GET", "/api/v1/alerts/sources" },
        { "PUT", "/api/v1/alerts/00000000-0000-0000-0000-000000000001/read" },
        { "DELETE", "/api/v1/alerts/00000000-0000-0000-0000-000000000001/read" },
        { "POST", "/api/v1/alerts/read-all" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task CA12_every_endpoint_answers_401_without_session(string method, string path)
    {
        using var client = Factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Add("X-CSRF", "1");

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative)), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
