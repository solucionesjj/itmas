using Itmas3.Application.Alerts;
using Itmas3.Domain.Authorization;
using Itmas3.Domain.Alerts;
using Itmas3.Infrastructure.Persistence;
using Itmas3.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Itmas3.IntegrationTests.Api.Alerts;

/// <summary>
/// Base of the alert tests: publishes through the real port in its own scope and controls the clock. The database is
/// shared, so every key carries a unique suffix.
/// </summary>
public abstract class AlertsTestBase : ApiTestBase
{
    private readonly WebApplicationFactory<Program> _app;

    protected AlertsTestBase(PostgreSqlFixture database)
        : base(database)
    {
        _app = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock)));
    }

    protected MutableClock Clock { get; } = new(new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero));

    protected static string Key() => $"key-{Guid.NewGuid():N}";

    protected async Task<PublishedAlert> PublishAsync(
        string source, string key, AlertSeverity severity = AlertSeverity.Low, string title = "T", TimeSpan? renotifyAfter = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IAlertPublisher>();
        var content = AlertContent.Create("test.event", severity, title, "Mensaje de prueba.", "/test/1");
        return await publisher.PublishAsync(new AlertDraft(source, key, content), renotifyAfter, Ct);
    }

    protected async Task<bool> ResolveAsync(string source, string key)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAlertPublisher>().ResolveAsync(source, key, Ct);
    }

    /// <summary>Runs <paramref name="work"/> in its own scope, so it can open a transaction on that scope's context.</summary>
    protected async Task InScopeAsync(Func<IServiceProvider, AppDbContext, Task> work)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await work(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected async Task<Alert> LoadAsync(Guid id)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Alerts.AsNoTracking().SingleAsync(alert => alert.Id == id, Ct);
    }

    protected async Task<int> CountByKeyAsync(string key)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Alerts.CountAsync(alert => alert.DedupKey == key, Ct);
    }

    protected async Task<int> ReadCountAsync(Guid alertId)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AlertReads.CountAsync(read => read.AlertId == alertId, Ct);
    }

    /// <summary>Gives <paramref name="user"/> a new policy with <paramref name="permission"/> and returns its id.</summary>
    protected async Task<Guid> GrantAsync(TestUser user, string permission)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var definition = await db.Permissions.SingleAsync(item => item.Id == permission, Ct);
        var policy = Policy.Create($"Política de prueba {Guid.NewGuid():N}", string.Empty, [definition], now);
        db.Policies.Add(policy);
        var entity = await db.Users.Include(item => item.PolicyAssignments).SingleAsync(item => item.Id == user.Id, Ct);
        entity.AssignPolicy(policy.Id, null, now);
        await db.SaveChangesAsync(Ct);
        await ApiFactory.BumpAuthorizationVersionAsync(db);
        return policy.Id;
    }

    protected async Task RevokeAsync(TestUser user, Guid policyId)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entity = await db.Users.Include(item => item.PolicyAssignments).SingleAsync(item => item.Id == user.Id, Ct);
        entity.RevokePolicy(policyId);
        await db.SaveChangesAsync(Ct);
        await ApiFactory.BumpAuthorizationVersionAsync(db);
    }

    /// <summary>Removes every alert (their reads go with them). Only for the tests that count alerts and run alone.</summary>
    protected async Task ClearAlertsAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Alerts.ExecuteDeleteAsync(Ct);
    }

    protected async Task ReadByAsync(TestUser user, Guid alertId)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO app.alert_reads (alert_id, user_id, read_at) VALUES ({alertId}, {user.Id}, {Clock.GetUtcNow()})", Ct);
    }

    public override async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>A clock tests move by hand.</summary>
    protected sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
