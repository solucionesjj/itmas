using Itmas3.Application.Alerts;
using Itmas3.Domain.Alerts;
using Itmas3.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace Itmas3.Infrastructure.Alerts;

/// <summary>
/// Publishes and resolves alerts with plain SQL on the scoped <see cref="AppDbContext"/> connection, so the statements join
/// the transaction the module opened (SPEC-0012 RF-4) and, without one, commit on their own. Publishing is a single
/// <c>INSERT … ON CONFLICT</c>: concurrent calls notify once (CA-2, CA-14). The title and message are never logged (§14).
/// </summary>
internal sealed partial class SqlAlertPublisher(
    AppDbContext db,
    IAlertSourceRegistry sources,
    TimeProvider timeProvider,
    ILogger<SqlAlertPublisher> logger) : IAlertPublisher
{
    // One statement: the renotify also drops the reads (CTE), so it is atomic even without an ambient transaction.
    private const string Upsert = """
        WITH up AS (
            INSERT INTO app.alerts (id, source, type, severity, title, message, link, dedup_key, created_at, notified_at, notify_count)
            VALUES (@id, @source, @type, @severity, @title, @message, @link, @key, @now, @now, 1)
            ON CONFLICT (source, dedup_key) WHERE resolved_at IS NULL DO UPDATE
               SET type = EXCLUDED.type, severity = EXCLUDED.severity, title = EXCLUDED.title, message = EXCLUDED.message,
                   link = EXCLUDED.link, notified_at = EXCLUDED.notified_at, notify_count = app.alerts.notify_count + 1
             WHERE @renotify_after IS NOT NULL AND app.alerts.notified_at <= EXCLUDED.notified_at - @renotify_after
            RETURNING id, (xmax = 0) AS inserted
        ), del AS (
            DELETE FROM app.alert_reads r USING up WHERE r.alert_id = up.id AND NOT up.inserted
        )
        SELECT id, inserted FROM up
        """;

    public async Task<PublishedAlert> PublishAsync(AlertDraft draft, TimeSpan? renotifyAfter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var source = sources.Find(draft.Source)
            ?? throw new InvalidOperationException($"La fuente de alertas «{draft.Source}» no está registrada.");
        var key = AlertRules.DedupKey(draft.DedupKey);
        var interval = AlertRules.RenotifyInterval(renotifyAfter);
        var content = draft.Content;
        var now = timeProvider.GetUtcNow();

        var (id, inserted) = await UpsertAsync(source.Key, key, interval, content, now, ct);
        PublishedAlert result;
        if (id is null)
        {
            // Not inserted and not due to renotify: the existing unresolved alert stays as it is (RF-2).
            var existing = await db.Database.SqlQuery<Guid>(
                    $"SELECT id AS \"Value\" FROM app.alerts WHERE source = {source.Key} AND dedup_key = {key} AND resolved_at IS NULL")
                .SingleAsync(ct);
            result = new PublishedAlert(existing, AlertPublication.Unchanged);
        }
        else if (inserted)
        {
            result = new PublishedAlert(id.Value, AlertPublication.Created);
        }
        else
        {
            result = new PublishedAlert(id.Value, AlertPublication.Renotified);
        }

        if (result.Outcome == AlertPublication.Unchanged)
        {
            LogUnchanged(logger, source.Key, content.Type, key, result.Outcome);
        }
        else
        {
            LogPublished(logger, source.Key, content.Type, key, result.Outcome);
        }

        return result;
    }

    public async Task<bool> ResolveAsync(string source, string dedupKey, CancellationToken ct)
    {
        var registered = sources.Find(source)
            ?? throw new InvalidOperationException($"La fuente de alertas «{source}» no está registrada.");
        var key = AlertRules.DedupKey(dedupKey);
        var now = timeProvider.GetUtcNow();
        var rows = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE app.alerts SET resolved_at = {now} WHERE source = {registered.Key} AND dedup_key = {key} AND resolved_at IS NULL", ct);
        LogResolved(logger, registered.Key, key, rows > 0);
        return rows > 0;
    }

    private async Task<(Guid? Id, bool Inserted)> UpsertAsync(
        string source, string key, TimeSpan? interval, AlertContent content, DateTimeOffset now, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var opened = connection.State != System.Data.ConnectionState.Open;
        if (opened)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            await using var command = (NpgsqlCommand)connection.CreateCommand();
            command.Transaction = (NpgsqlTransaction?)db.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = Upsert;
            command.Parameters.Add(new NpgsqlParameter("id", Guid.CreateVersion7(now)));
            command.Parameters.Add(new NpgsqlParameter("source", source));
            command.Parameters.Add(new NpgsqlParameter("type", content.Type));
            command.Parameters.Add(new NpgsqlParameter("severity", SeverityText(content.Severity)));
            command.Parameters.Add(new NpgsqlParameter("title", content.Title));
            command.Parameters.Add(new NpgsqlParameter("message", content.Message));
            command.Parameters.Add(new NpgsqlParameter("link", NpgsqlDbType.Text) { Value = (object?)content.Link ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("key", key));
            command.Parameters.Add(new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now.UtcDateTime });
            command.Parameters.Add(new NpgsqlParameter("renotify_after", NpgsqlDbType.Interval) { Value = (object?)interval ?? DBNull.Value });

            await using var reader = await command.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct) ? (reader.GetGuid(0), reader.GetBoolean(1)) : (null, false);
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Alert published: source {Source}, type {AlertType}, key {DedupKey}, result {Result}.")]
    private static partial void LogPublished(ILogger logger, string source, string alertType, string dedupKey, AlertPublication result);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Alert unchanged: source {Source}, type {AlertType}, key {DedupKey}, result {Result}.")]
    private static partial void LogUnchanged(ILogger logger, string source, string alertType, string dedupKey, AlertPublication result);

    [LoggerMessage(Level = LogLevel.Information, Message = "Alert resolution: source {Source}, key {DedupKey}, resolved {Resolved}.")]
    private static partial void LogResolved(ILogger logger, string source, string dedupKey, bool resolved);

    internal static string SeverityText(AlertSeverity severity) => severity.ToString().ToLowerInvariant();
}
