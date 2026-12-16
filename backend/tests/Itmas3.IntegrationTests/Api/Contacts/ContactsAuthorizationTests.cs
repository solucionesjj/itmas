using System.Net;
using System.Net.Http.Headers;
using Itmas3.Application.Contacts;
using Itmas3.IntegrationTests.Infrastructure;
using Itmas3.UnitTests.Infrastructure.Contacts;

namespace Itmas3.IntegrationTests.Api.Contacts;

/// <summary>
/// SPEC-0013 CA-20: every endpoint answers 401 without a session and 403 without its permission; the ones that change something
/// need both permissions (§7).
/// </summary>
public sealed class ContactsAuthorizationTests(PostgreSqlFixture database) : ContactsTestBase(database)
{
    private sealed record Endpoint(string Name, HttpMethod Method, string Path, string? Body, bool Manages);

    private static readonly Endpoint[] Endpoints =
    [
        new("list", HttpMethod.Get, "/api/v1/contacts", null, false),
        new("detail", HttpMethod.Get, "/api/v1/contacts/{id}", null, false),
        new("areas", HttpMethod.Get, "/api/v1/contact-areas", null, false),
        new("customers", HttpMethod.Get, "/api/v1/customers", null, false),
        new("customer", HttpMethod.Get, "/api/v1/customers/{id}", null, false),
        new("create-contact", HttpMethod.Post, "/api/v1/contacts", "{}", true),
        new("update-contact", HttpMethod.Put, "/api/v1/contacts/{id}", "{}", true),
        new("delete-contact", HttpMethod.Delete, "/api/v1/contacts/{id}", null, true),
        new("create-customer", HttpMethod.Post, "/api/v1/customers", "{}", true),
        new("rename-customer", HttpMethod.Put, "/api/v1/customers/{id}", "{}", true),
        new("merge-customers", HttpMethod.Post, "/api/v1/customers/{id}/merge", "{}", true),
        new("merge-preview", HttpMethod.Post, "/api/v1/customers/{id}/merge?dryRun=true", "{}", true),
        new("delete-customer", HttpMethod.Delete, "/api/v1/customers/{id}", null, true),
        new("import-template", HttpMethod.Get, "/api/v1/contact-imports/template", null, true),
        new("import", HttpMethod.Post, "/api/v1/contact-imports", "{}", true),
        new("import-preview", HttpMethod.Post, "/api/v1/contact-imports?dryRun=true", "{}", true),
    ];

    public static TheoryData<string> EndpointNames => [.. Endpoints.Select(endpoint => endpoint.Name)];

    public static TheoryData<string> ManagingEndpointNames => [.. Endpoints.Where(endpoint => endpoint.Manages).Select(endpoint => endpoint.Name)];

    [Theory]
    [MemberData(nameof(EndpointNames))]
    public async Task CA20_without_a_session_every_endpoint_answers_401(string name)
    {
        using var client = Factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Add("X-CSRF", "1");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Request(name), Ct)).StatusCode);
    }

    [Theory]
    [MemberData(nameof(EndpointNames))]
    public async Task CA20_without_permissions_every_endpoint_answers_403(string name)
    {
        var client = await Factory.CreateAuthenticatedClientAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Request(name), Ct)).StatusCode);
    }

    [Theory]
    [MemberData(nameof(EndpointNames))]
    public async Task CA20_read_alone_opens_the_queries_and_nothing_else(string name)
    {
        var client = await Factory.CreateAuthenticatedClientAsync(false, ContactPermissions.Read);

        var response = await client.SendAsync(Request(name), Ct);

        if (Endpoints.Single(endpoint => endpoint.Name == name).Manages)
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        else
        {
            Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.NotFound });
        }
    }

    [Theory]
    [MemberData(nameof(ManagingEndpointNames))]
    public async Task CA20_manage_alone_is_not_enough(string name)
    {
        var client = await Factory.CreateAuthenticatedClientAsync(false, ContactPermissions.Manage);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Request(name), Ct)).StatusCode);
    }

    [Theory]
    [MemberData(nameof(ManagingEndpointNames))]
    public async Task CA20_with_both_permissions_the_endpoint_is_reached(string name)
    {
        var client = await AdminAsync();

        var response = await client.SendAsync(Request(name), Ct);

        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True((int)response.StatusCode < 500, response.StatusCode.ToString());
    }

    private static HttpRequestMessage Request(string name)
    {
        var endpoint = Endpoints.Single(item => item.Name == name);
        var path = endpoint.Path.Replace("{id}", Guid.NewGuid().ToString(), StringComparison.Ordinal);
        var request = new HttpRequestMessage(endpoint.Method, Url(path));
        if (endpoint.Body is not null)
        {
            request.Content = Json(endpoint.Body);
            if (endpoint.Path.StartsWith("/api/v1/contact-imports", StringComparison.Ordinal))
            {
                request.Content.Headers.ContentType = new MediaTypeHeaderValue(WorkbookBuilder.ContentType);
            }
        }

        return request;
    }
}
