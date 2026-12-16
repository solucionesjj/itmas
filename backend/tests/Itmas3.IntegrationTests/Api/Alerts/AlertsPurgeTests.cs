using Itmas3.Application.Alerts;
using Itmas3.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Itmas3.IntegrationTests.Api.Alerts;

/// <summary>SPEC-0012 CA-11: the purge removes the alerts resolved past the retention and their reads.</summary>
[Collection(nameof(AlertsCollection))]
public sealed class AlertsPurgeTests(PostgreSqlFixture database) : AlertsInboxTestBase(database)
{
    [Fact]
    public async Task CA11_purge_deletes_only_alerts_resolved_over_180_days_ago()
    {
        var today = Clock.Now;
        var user = await Factory.CreateUserAsync(false, TestRead);

        Clock.Now = today.AddDays(-181);
        var old = Key();
        var expired = await PublishAsync("test", old);
        await ReadByAsync(user, expired.Id);
        await ResolveAsync("test", old);

        Clock.Now = today.AddDays(-179);
        var recentKey = Key();
        var recent = await PublishAsync("test", recentKey);
        await ReadByAsync(user, recent.Id);
        await ResolveAsync("test", recentKey);

        Clock.Now = today.AddDays(-400);
        var unresolved = await PublishAsync("test", Key());

        Clock.Now = today;
        var deleted = await InScopeValueAsync(provider => provider.GetRequiredService<PurgeResolvedAlertsHandler>().HandleAsync(Ct));

        Assert.Equal(1, deleted);
        Assert.Equal(0, await CountByIdAsync(expired.Id));
        Assert.Equal(0, await ReadCountAsync(expired.Id));
        Assert.Equal(1, await CountByIdAsync(recent.Id));
        Assert.Equal(1, await ReadCountAsync(recent.Id));
        Assert.Equal(1, await CountByIdAsync(unresolved.Id));
    }

    private async Task<T> InScopeValueAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        var result = default(T)!;
        await InScopeAsync(async (provider, _) => result = await work(provider));
        return result;
    }

    private async Task<int> CountByIdAsync(Guid id)
    {
        var count = 0;
        await InScopeAsync(async (_, db) => count = await db.Alerts.CountAsync(alert => alert.Id == id, Ct));
        return count;
    }
}
