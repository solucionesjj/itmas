using Itmas3.Application.Alerts;
using Itmas3.Domain.Alerts;
using Itmas3.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Itmas3.IntegrationTests.Api.Alerts;

/// <summary>SPEC-0012 CA-2, CA-3, CA-4 and CA-14 against PostgreSQL, with a controlled clock.</summary>
public sealed class AlertPublisherTests(PostgreSqlFixture database) : AlertsTestBase(database)
{
    private static readonly TimeSpan Week = TimeSpan.FromDays(7);

    [Fact]
    public async Task CA02_publishing_twice_returns_the_same_alert()
    {
        var key = Key();
        var a = await PublishAsync("test", key);
        var b = await PublishAsync("test", key, title: "Otro", severity: AlertSeverity.High);

        Assert.Equal(AlertPublication.Created, a.Outcome);
        Assert.Equal(a.Id, b.Id);
        Assert.Equal(AlertPublication.Unchanged, b.Outcome);
        var stored = await LoadAsync(a.Id);
        Assert.Equal("T", stored.Title);
        Assert.Equal(AlertSeverity.Low, stored.Severity);
    }

    [Fact]
    public async Task CA02_concurrent_publications_create_one_alert()
    {
        var key = Key();

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Task.Run(() => PublishAsync("test", key), Ct)));

        Assert.Single(results.Select(result => result.Id).Distinct());
        Assert.Equal(1, results.Count(result => result.Outcome == AlertPublication.Created));
        Assert.Equal(1, await CountByKeyAsync(key));
    }

    [Fact]
    public async Task CA03_after_resolving_the_same_key_creates_a_new_alert()
    {
        var key = Key();
        var first = await PublishAsync("test", key);

        Assert.True(await ResolveAsync("test", key));
        var second = await PublishAsync("test", key);

        Assert.Equal(AlertPublication.Created, second.Outcome);
        Assert.NotEqual(first.Id, second.Id);
        Assert.NotNull((await LoadAsync(first.Id)).ResolvedAt);
        Assert.True(await ResolveAsync("test", key));
        Assert.False(await ResolveAsync("test", key));
    }

    [Fact]
    public async Task CA04_a_rolled_back_transaction_leaves_no_alert()
    {
        var key = Key();

        await InScopeAsync(async (services, db) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(Ct);
            var content = AlertContent.Create("test.event", AlertSeverity.Low, "T", "Mensaje de prueba.", null);
            await services.GetRequiredService<IAlertPublisher>().PublishAsync(new AlertDraft("test", key, content), null, Ct);
            await transaction.RollbackAsync(Ct);
        });

        Assert.Equal(0, await CountByKeyAsync(key));
    }

    [Fact]
    public async Task CA14_renotify_respects_the_interval()
    {
        var key = Key();
        var t0 = Clock.Now;
        var alert = await PublishAsync("test", key);
        await ReadByAsync(await Factory.CreateUserAsync(), alert.Id);
        await ReadByAsync(await Factory.CreateUserAsync(), alert.Id);

        Clock.Now = t0.AddDays(3);
        var early = await PublishAsync("test", key, renotifyAfter: Week);
        var afterEarly = await LoadAsync(alert.Id);

        Assert.Equal(AlertPublication.Unchanged, early.Outcome);
        Assert.Equal(1, afterEarly.NotifyCount);
        Assert.Equal(2, await ReadCountAsync(alert.Id));

        Clock.Now = t0.AddDays(8);
        var due = await PublishAsync("test", key, AlertSeverity.High, "Nuevo", Week);
        var afterDue = await LoadAsync(alert.Id);

        Assert.Equal(AlertPublication.Renotified, due.Outcome);
        Assert.Equal(alert.Id, due.Id);
        Assert.Equal(2, afterDue.NotifyCount);
        Assert.Equal(t0.AddDays(8), afterDue.NotifiedAt);
        Assert.Equal(t0, afterDue.CreatedAt);
        Assert.Equal("Nuevo", afterDue.Title);
        Assert.Equal(AlertSeverity.High, afterDue.Severity);
        Assert.Equal(0, await ReadCountAsync(alert.Id));
    }

    [Fact]
    public async Task CA14_without_an_interval_a_later_publication_never_renotifies()
    {
        var key = Key();
        var alert = await PublishAsync("test", key);

        Clock.Now = Clock.Now.AddDays(30);
        var later = await PublishAsync("test", key, title: "Otro");

        Assert.Equal(AlertPublication.Unchanged, later.Outcome);
        Assert.Equal(1, (await LoadAsync(alert.Id)).NotifyCount);
    }

    [Fact]
    public async Task CA14_concurrent_renotifications_count_once()
    {
        var key = Key();
        var alert = await PublishAsync("test", key);
        Clock.Now = Clock.Now.AddDays(8);

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(() => PublishAsync("test", key, renotifyAfter: Week), Ct)));

        Assert.Equal(1, results.Count(result => result.Outcome == AlertPublication.Renotified));
        Assert.Equal(4, results.Count(result => result.Outcome == AlertPublication.Unchanged));
        Assert.Equal(2, (await LoadAsync(alert.Id)).NotifyCount);
    }

    [Fact]
    public async Task An_unregistered_source_is_a_programming_error() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => PublishAsync("nope", Key()));

    [Fact]
    public async Task Resolving_an_unregistered_source_is_a_programming_error() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => ResolveAsync("nope", Key()));

    [Fact]
    public async Task An_interval_under_one_hour_is_refused()
    {
        var exception = await Assert.ThrowsAsync<Itmas3.Domain.Common.DomainException>(
            () => PublishAsync("test", Key(), renotifyAfter: TimeSpan.FromMinutes(59)));

        Assert.Contains("1 hora", exception.Message);
    }
}
