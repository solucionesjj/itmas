using Itmas3.Application.Alerts;
using Itmas3.Application.Alerts.Queries;
using Itmas3.Application.Common;
using Itmas3.Domain.Alerts;
using Itmas3.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Itmas3.Infrastructure.Alerts;

/// <summary>Read-only projections of the alert center. Titles and messages are never logged (SPEC-0012 §14).</summary>
internal sealed class AlertQueries(AppDbContext db, IAlertSourceRegistry registry) : IAlertQueries
{
    public async Task<PagedResult<AlertView>> ListAsync(
        IReadOnlyCollection<string> sources, Guid userId, AlertFilter filter, PageRequest page, CancellationToken ct)
    {
        var alerts = Filtered(sources, userId, filter);
        var total = await alerts.CountAsync(ct);
        var rows = await alerts
            .OrderByDescending(alert => alert.NotifiedAt).ThenByDescending(alert => alert.Id)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(alert => new
            {
                Alert = alert,
                Read = db.AlertReads.Any(read => read.AlertId == alert.Id && read.UserId == userId),
            })
            .ToListAsync(ct);

        var items = rows.Select(row => new AlertView(
            row.Alert.Id,
            row.Alert.Source,
            registry.Find(row.Alert.Source)?.DisplayName ?? row.Alert.Source,
            row.Alert.Type,
            row.Alert.Severity,
            row.Alert.Title,
            row.Alert.Message,
            row.Alert.Link,
            row.Alert.CreatedAt,
            row.Alert.NotifiedAt,
            row.Alert.NotifyCount,
            row.Read,
            row.Alert.ResolvedAt)).ToList();
        return new PagedResult<AlertView>(items, page.Page, page.PageSize, total);
    }

    public Task<int> CountUnreadAsync(IReadOnlyCollection<string> sources, Guid userId, CancellationToken ct) =>
        Filtered(sources, userId, new AlertFilter(null, null, AlertState.Unread)).CountAsync(ct);

    public Task<bool> IsVisibleAsync(Guid alertId, IReadOnlyCollection<string> sources, CancellationToken ct) =>
        db.Alerts.AsNoTracking().AnyAsync(alert => alert.Id == alertId && sources.Contains(alert.Source), ct);

    private IQueryable<Alert> Filtered(IReadOnlyCollection<string> sources, Guid userId, AlertFilter filter)
    {
        var alerts = db.Alerts.AsNoTracking().Where(alert => sources.Contains(alert.Source));
        if (filter.Source is { } source)
        {
            alerts = alerts.Where(alert => alert.Source == source);
        }

        if (filter.Severity is { } severity)
        {
            alerts = alerts.Where(alert => alert.Severity == severity);
        }

        return filter.State switch
        {
            AlertState.Unread => alerts.Where(alert => alert.ResolvedAt == null
                && !db.AlertReads.Any(read => read.AlertId == alert.Id && read.UserId == userId)),
            AlertState.Resolved => alerts.Where(alert => alert.ResolvedAt != null),
            _ => alerts,
        };
    }
}
