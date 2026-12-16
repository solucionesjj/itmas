using System.Diagnostics;
using Itmas3.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Itmas3.IntegrationTests.Api.Alerts;

/// <summary>SPEC-0012 RNF-1: the unread count, which the bell asks every minute, answers in under 200 ms with 100 000 alerts.</summary>
[Collection(nameof(PerformanceCollection))]
public sealed class AlertsPerformanceTests(PostgreSqlFixture database) : AlertsInboxTestBase(database)
{
    private static readonly TimeSpan Budget = TimeSpan.FromMilliseconds(200);

    [Fact]
    public async Task RNF1_the_unread_count_answers_within_the_budget_with_100000_alerts()
    {
        var users = new List<TestUser>();
        for (var index = 0; index < 50; index++)
        {
            users.Add(await Factory.CreateUserAsync(false, TestRead));
        }

        await SeedAsync(users);
        try
        {
            var client = Factory.CreateClientFor(users[0]);
            var expected = await CountAsync(client);
            Assert.InRange(expected, 1, 100_000);
            _ = await CountAsync(client);
            _ = await CountAsync(client);

            var times = new List<TimeSpan>();
            for (var run = 0; run < 5; run++)
            {
                var stopwatch = Stopwatch.StartNew();
                var response = await client.GetAsync(Url("/api/v1/alerts/unread-count"), Ct);
                stopwatch.Stop();
                response.EnsureSuccessStatusCode();
                times.Add(stopwatch.Elapsed);
            }

            TestContext.Current.SendDiagnosticMessage($"Unread count of {expected} alerts: {string.Join(", ", times.Select(time => $"{time.TotalMilliseconds:F0} ms"))}");
            var median = times.Order().ElementAt(times.Count / 2);
            Assert.True(median < Budget, $"The median count took {median}; runs: {string.Join(", ", times.Select(time => $"{time.TotalMilliseconds:F0} ms"))}.");
        }
        finally
        {
            await ClearAlertsAsync();
        }
    }

    /// <summary>100 000 alerts of the two sources (one in ten resolved) and about 1 000 reads for each person.</summary>
    private async Task SeedAsync(List<TestUser> users)
    {
        await InScopeAsync(async (_, db) =>
        {
            await db.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO app.alerts (id, source, type, severity, title, message, link, dedup_key, created_at, notified_at, notify_count, resolved_at)
                SELECT gen_random_uuid(), CASE WHEN n % 2 = 0 THEN 'test' ELSE 'other' END, 'perf.event',
                       (ARRAY['critical','high','medium','low','info'])[n % 5 + 1], 'Alerta ' || n, 'Mensaje de prueba.', '/test/' || n,
                       'perf-' || n, now() - make_interval(secs => n), now() - make_interval(secs => n), 1,
                       CASE WHEN n % 10 = 0 THEN now() END
                FROM generate_series(1, 100000) AS n
                """, Ct);
            foreach (var user in users)
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    INSERT INTO app.alert_reads (alert_id, user_id, read_at)
                    SELECT id, {user.Id}, now() FROM app.alerts WHERE random() < 0.01
                    """, Ct);
            }

            await db.Database.ExecuteSqlRawAsync("ANALYZE app.alerts", Ct);
            await db.Database.ExecuteSqlRawAsync("ANALYZE app.alert_reads", Ct);
        });
    }
}
