using System.Net;
using System.Text.Json;
using Itmas3.Domain.Alerts;
using Itmas3.IntegrationTests.Infrastructure;

namespace Itmas3.IntegrationTests.Api.Alerts;

/// <summary>SPEC-0012 §12.1: the inbox of the person (CA-5, CA-6, CA-7, CA-9, CA-14).</summary>
[Collection(nameof(AlertsCollection))]
public sealed class AlertsEndpointsTests(PostgreSqlFixture database) : AlertsInboxTestBase(database)
{
    [Fact]
    public async Task CA05_visibility_follows_the_permission_at_query_time()
    {
        var other = await PublishAsync("other", Key());
        Clock.Now = Clock.Now.AddMinutes(1);
        var own = await PublishAsync("test", Key());
        var (user, client) = await UserAsync(TestRead);

        Assert.Equal([own.Id], await IdsAsync(client, "?state=all"));
        Assert.Empty(await IdsAsync(client, "?state=all&source=other"));
        Assert.Equal(0, (await GetAsync(client, "/api/v1/alerts?source=other")).GetProperty("total").GetInt32());

        var policyId = await GrantAsync(user, OtherRead);
        Assert.Equal([own.Id, other.Id], await IdsAsync(client, "?state=all"));
        Assert.Equal([other.Id], await IdsAsync(client, "?state=all&source=other"));
        Assert.Equal(2, await CountAsync(client));

        await RevokeAsync(user, policyId);
        Assert.Equal([own.Id], await IdsAsync(client, "?state=all"));
        Assert.Equal(1, await CountAsync(client));
    }

    [Fact]
    public async Task CA06_reading_is_personal_and_invisible_alerts_are_404()
    {
        var first = await PublishAsync("test", Key());
        var second = await PublishAsync("test", Key());
        var invisible = await PublishAsync("other", Key());
        var (_, a) = await UserAsync(TestRead);
        var (_, b) = await UserAsync(TestRead);

        Assert.Equal(HttpStatusCode.NoContent, (await PutReadAsync(a, first.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await PutReadAsync(a, first.Id)).StatusCode);
        Assert.Equal([second.Id], await IdsAsync(a, string.Empty));
        Assert.Equal(2, (await IdsAsync(b, string.Empty)).Count);

        Assert.Equal(HttpStatusCode.NotFound, (await PutReadAsync(a, invisible.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.DeleteAsync(Url($"/api/v1/alerts/{invisible.Id}/read"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutReadAsync(a, Guid.NewGuid())).StatusCode);
        Assert.Equal(0, await ReadCountAsync(invisible.Id));

        // read-all only marks the visible alerts that meet the filter, only for the caller.
        Assert.Equal(1, await ReadAllAsync(a, new { source = "test" }));
        Assert.Equal(0, await CountAsync(a));
        Assert.Equal(2, await CountAsync(b));
        Assert.Equal(0, await ReadCountAsync(invisible.Id));

        // Without a source of the filter it still stays in the visible ones.
        Assert.Equal(2, await ReadAllAsync(b));
        Assert.Equal(0, await ReadCountAsync(invisible.Id));
    }

    [Fact]
    public async Task CA06_marking_as_unread_is_idempotent()
    {
        var alert = await PublishAsync("test", Key());
        var (_, client) = await UserAsync(TestRead);
        await PutReadAsync(client, alert.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(Url($"/api/v1/alerts/{alert.Id}/read"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(Url($"/api/v1/alerts/{alert.Id}/read"), Ct)).StatusCode);
        Assert.Equal(1, await CountAsync(client));
    }

    [Fact]
    public async Task CA07_the_count_has_only_unread_and_unresolved_alerts_of_allowed_sources()
    {
        var (user, client) = await UserAsync(TestRead);
        var read = await PublishAsync("test", Key());
        var resolvedKey = Key();
        await PublishAsync("test", resolvedKey);
        await PublishAsync("test", Key());
        await PublishAsync("other", Key());
        await ReadByAsync(user, read.Id);
        await ResolveAsync("test", resolvedKey);

        Assert.Equal(1, await CountAsync(client));
        Assert.Single(await IdsAsync(client, string.Empty));
    }

    [Fact]
    public async Task CA09_filters_and_pages()
    {
        var (_, client) = await UserAsync(TestRead, OtherRead);
        var start = Clock.Now;
        var ids = new List<Guid>();
        (string Source, AlertSeverity Severity)[] plan =
        [
            ("test", AlertSeverity.Critical), ("test", AlertSeverity.Low), ("other", AlertSeverity.Critical),
            ("test", AlertSeverity.Critical), ("test", AlertSeverity.Info),
        ];
        var keys = new List<string>();
        foreach (var (source, severity) in plan)
        {
            Clock.Now = start.AddMinutes(ids.Count);
            var key = Key();
            keys.Add(key);
            ids.Add((await PublishAsync(source, key, severity)).Id);
        }

        await ResolveAsync("test", keys[0]);

        // Newest first.
        Assert.Equal([.. ids.AsEnumerable().Reverse()], await IdsAsync(client, "?state=all"));
        Assert.Equal([ids[3], ids[2]], await IdsAsync(client, "?state=all&severity=critical&pageSize=2"));
        Assert.Equal([ids[0]], await IdsAsync(client, "?state=all&severity=critical&pageSize=2&page=2"));
        Assert.Equal([ids[0]], await IdsAsync(client, "?state=resolved"));
        Assert.Equal([ids[4], ids[3]], await IdsAsync(client, "?state=all&source=test&pageSize=2"));
        Assert.Equal([ids[1], ids[0]], await IdsAsync(client, "?state=all&source=test&pageSize=2&page=2"));
        Assert.Equal([ids[3]], await IdsAsync(client, "?state=unread&source=test&severity=critical"));

        var page = await GetAsync(client, "/api/v1/alerts?state=all&source=test&pageSize=2&page=2");
        Assert.Equal(4, page.GetProperty("total").GetInt32());
        Assert.Equal(2, page.GetProperty("page").GetInt32());
        Assert.Equal(2, page.GetProperty("pageSize").GetInt32());

        var first = (await GetAsync(client, "/api/v1/alerts?state=all&severity=low")).GetProperty("items")[0];
        Assert.Equal("low", first.GetProperty("severity").GetString());
        Assert.Equal("test", first.GetProperty("source").GetString());
        Assert.Equal("Fuente de prueba", first.GetProperty("sourceName").GetString());
        Assert.False(first.GetProperty("read").GetBoolean());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("resolvedAt").ValueKind);
        Assert.Equal(1, first.GetProperty("notifyCount").GetInt32());
    }

    [Fact]
    public async Task CA14_a_renotified_alert_comes_first_and_unread_again()
    {
        var (first, a) = await UserAsync(TestRead);
        var (second, b) = await UserAsync(TestRead);
        var t0 = Clock.Now;
        var key = Key();
        var alert = await PublishAsync("test", key, AlertSeverity.High, "Antes", TimeSpan.FromDays(7));
        Clock.Now = t0.AddDays(1);
        var newer = await PublishAsync("test", Key());
        await ReadByAsync(first, alert.Id);
        await ReadByAsync(second, alert.Id);
        await ReadByAsync(first, newer.Id);
        await ReadByAsync(second, newer.Id);
        Assert.Equal(0, await CountAsync(a));

        Clock.Now = t0.AddDays(3);
        await PublishAsync("test", key, AlertSeverity.Critical, "Después", TimeSpan.FromDays(7));
        Assert.Equal(0, await CountAsync(a));

        Clock.Now = t0.AddDays(8);
        await PublishAsync("test", key, AlertSeverity.Critical, "Después", TimeSpan.FromDays(7));

        foreach (var client in new[] { a, b })
        {
            Assert.Equal(1, await CountAsync(client));
            var menu = (await GetAsync(client, "/api/v1/alerts?state=unread&pageSize=10")).GetProperty("items");
            Assert.Equal(1, menu.GetArrayLength());
            Assert.Equal(alert.Id, menu[0].GetProperty("id").GetGuid());
            Assert.Equal("Después", menu[0].GetProperty("title").GetString());
            Assert.Equal(2, menu[0].GetProperty("notifyCount").GetInt32());
            Assert.Equal([alert.Id, newer.Id], await IdsAsync(client, "?state=all"));
        }
    }

    [Fact]
    public async Task A_resolved_alert_can_still_be_marked()
    {
        var key = Key();
        var alert = await PublishAsync("test", key);
        var (_, client) = await UserAsync(TestRead);
        Assert.True(await ResolveAsync("test", key));
        Assert.Equal(0, await CountAsync(client));

        Assert.Equal(HttpStatusCode.NoContent, (await PutReadAsync(client, alert.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(Url($"/api/v1/alerts/{alert.Id}/read"), Ct)).StatusCode);

        var item = (await GetAsync(client, "/api/v1/alerts?state=all")).GetProperty("items")[0];
        Assert.Equal(alert.Id, item.GetProperty("id").GetGuid());
        Assert.NotEqual(JsonValueKind.Null, item.GetProperty("resolvedAt").ValueKind);
    }

    [Fact]
    public async Task A_person_without_alert_permissions_gets_empty_results()
    {
        await PublishAsync("test", Key());
        var (_, client) = await UserAsync();

        Assert.Empty((await GetAsync(client, "/api/v1/alerts/sources")).EnumerateArray());
        Assert.Equal(0, await CountAsync(client));
        var page = await GetAsync(client, "/api/v1/alerts?state=all");
        Assert.Equal(0, page.GetProperty("items").GetArrayLength());
        Assert.Equal(0, page.GetProperty("total").GetInt32());
        Assert.Equal(0, await ReadAllAsync(client));
    }

    [Fact]
    public async Task The_sources_are_the_ones_the_person_can_see()
    {
        var (_, client) = await UserAsync(OtherRead);

        var sources = (await GetAsync(client, "/api/v1/alerts/sources")).EnumerateArray().ToList();

        var only = Assert.Single(sources);
        Assert.Equal("other", only.GetProperty("key").GetString());
        Assert.Equal("Otra fuente de prueba", only.GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("state=nope")]
    [InlineData("severity=x")]
    [InlineData("pageSize=101")]
    [InlineData("pageSize=0")]
    [InlineData("page=0")]
    public async Task Invalid_query_is_400(string query)
    {
        var (_, client) = await UserAsync(TestRead);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Url($"/api/v1/alerts?{query}"), Ct)).StatusCode);
    }

    [Theory]
    [InlineData("""{"state":"nope"}""")]
    [InlineData("""{"severity":"x"}""")]
    public async Task Invalid_read_all_body_is_400(string body)
    {
        var (_, client) = await UserAsync(TestRead);
        using var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(Url("/api/v1/alerts/read-all"), content, Ct)).StatusCode);
    }
}
