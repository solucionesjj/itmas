using Itmas3.Application.Common;
using Itmas3.Domain.Alerts;

namespace Itmas3.Application.Alerts.Queries;

/// <summary>Which alerts a person lists: <c>Unread</c> = not read by them and not resolved (the bell), <c>Resolved</c>, or <c>All</c>.</summary>
public enum AlertState
{
    Unread,
    All,
    Resolved,
}

public sealed record AlertFilter(string? Source, AlertSeverity? Severity, AlertState State);

public sealed record AlertView(
    Guid Id,
    string Source,
    string SourceName,
    string Type,
    AlertSeverity Severity,
    string Title,
    string Message,
    string? Link,
    DateTimeOffset CreatedAt,
    DateTimeOffset NotifiedAt,
    int NotifyCount,
    bool Read,
    DateTimeOffset? ResolvedAt);

/// <summary>Read side of the alert center (SPEC-0012 §12.1). Every call receives the sources the caller may see (RF-8).</summary>
public interface IAlertQueries
{
    Task<PagedResult<AlertView>> ListAsync(
        IReadOnlyCollection<string> sources, Guid userId, AlertFilter filter, PageRequest page, CancellationToken ct);

    /// <summary>Same condition as <see cref="AlertState.Unread"/> (CA-7).</summary>
    Task<int> CountUnreadAsync(IReadOnlyCollection<string> sources, Guid userId, CancellationToken ct);

    Task<bool> IsVisibleAsync(Guid alertId, IReadOnlyCollection<string> sources, CancellationToken ct);
}

/// <summary>Write side: personal read state and the purge. Plain SQL, idempotent.</summary>
public interface IAlertReadStore
{
    Task MarkReadAsync(Guid alertId, Guid userId, DateTimeOffset now, CancellationToken ct);

    Task MarkUnreadAsync(Guid alertId, Guid userId, CancellationToken ct);

    /// <summary>Reads every alert of <paramref name="sources"/> that meets the filter and the person has not read. Returns how many it inserted.</summary>
    Task<int> MarkAllReadAsync(IReadOnlyCollection<string> sources, Guid userId, AlertFilter filter, DateTimeOffset now, CancellationToken ct);

    Task<int> DeleteResolvedBeforeAsync(DateTimeOffset limit, CancellationToken ct);
}
