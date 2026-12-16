using Itmas3.Domain.Alerts;

namespace Itmas3.Application.Alerts;

public sealed record AlertDraft(string Source, string DedupKey, AlertContent Content);

public enum AlertPublication
{
    Created,
    Renotified,
    Unchanged,
}

public sealed record PublishedAlert(Guid Id, AlertPublication Outcome);

/// <summary>
/// Port the modules use to publish and resolve alerts (SPEC-0012 RF-1..RF-4). The implementation shares the
/// transaction of the module's unit of work, so an alert exists only if the change that caused it is committed.
/// </summary>
public interface IAlertPublisher
{
    /// <summary>
    /// Publishes an alert. The same unresolved source and key is the same alert: nothing changes unless
    /// <paramref name="renotifyAfter"/> has passed since the last notice, which updates it and makes it unread for everyone.
    /// </summary>
    /// <exception cref="InvalidOperationException">The source is not registered.</exception>
    Task<PublishedAlert> PublishAsync(AlertDraft draft, TimeSpan? renotifyAfter, CancellationToken ct);

    /// <summary>Resolves the unresolved alert of the source and key. False when there was none.</summary>
    Task<bool> ResolveAsync(string source, string dedupKey, CancellationToken ct);
}
