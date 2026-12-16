using Itmas3.Application.Alerts.Queries;
using Itmas3.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Itmas3.Infrastructure.Alerts;

/// <summary>Personal read state and purge of alerts, with SQL: each operation is one idempotent statement.</summary>
internal sealed class AlertReadStore(AppDbContext db) : IAlertReadStore
{
    public async Task MarkReadAsync(Guid alertId, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        // Selecting from alerts means an alert purged meanwhile is a no-op instead of a foreign key violation.
        var utc = now.UtcDateTime;
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO app.alert_reads (alert_id, user_id, read_at)
            SELECT id, {userId}, {utc} FROM app.alerts WHERE id = {alertId}
            ON CONFLICT (alert_id, user_id) DO NOTHING
            """, ct);
    }

    public async Task MarkUnreadAsync(Guid alertId, Guid userId, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM app.alert_reads WHERE alert_id = {alertId} AND user_id = {userId}", ct);

    public Task<int> MarkAllReadAsync(
        IReadOnlyCollection<string> sources, Guid userId, AlertFilter filter, DateTimeOffset now, CancellationToken ct)
    {
        // The fragments are constants; every value is a parameter.
        var state = filter.State switch
        {
            AlertState.Unread => "AND a.resolved_at IS NULL",
            AlertState.Resolved => "AND a.resolved_at IS NOT NULL",
            _ => string.Empty,
        };
        var sql = $"""
            INSERT INTO app.alert_reads (alert_id, user_id, read_at)
            SELECT a.id, @user, @now FROM app.alerts a
            WHERE a.source = ANY(@sources)
              AND (@source IS NULL OR a.source = @source)
              AND (@severity IS NULL OR a.severity = @severity)
              {state}
            ON CONFLICT (alert_id, user_id) DO NOTHING
            """;
        return db.Database.ExecuteSqlRawAsync(
            sql,
            [
                new NpgsqlParameter("user", userId),
                new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now.UtcDateTime },
                new NpgsqlParameter("sources", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = sources.ToArray() },
                new NpgsqlParameter("source", NpgsqlDbType.Text) { Value = (object?)filter.Source ?? DBNull.Value },
                new NpgsqlParameter("severity", NpgsqlDbType.Text)
                {
                    Value = filter.Severity is { } severity ? SqlAlertPublisher.SeverityText(severity) : DBNull.Value,
                },
            ],
            ct);
    }

    // The reads go with their alert (foreign key with cascade, §13).
    public Task<int> DeleteResolvedBeforeAsync(DateTimeOffset limit, CancellationToken ct) =>
        db.Alerts.Where(alert => alert.ResolvedAt != null && alert.ResolvedAt < limit).ExecuteDeleteAsync(ct);
}
