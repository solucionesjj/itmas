using Itmas3.Application.Alerts.Queries;

namespace Itmas3.Application.Alerts;

/// <summary>Use case: delete the alerts resolved more than the retention period ago; their reads go with them (RF-16). Unresolved alerts stay.</summary>
public sealed class PurgeResolvedAlertsHandler(IAlertReadStore store, AlertSettings settings, TimeProvider clock)
{
    public Task<int> HandleAsync(CancellationToken ct) =>
        store.DeleteResolvedBeforeAsync(clock.GetUtcNow().AddDays(-settings.RetentionDays), ct);
}
