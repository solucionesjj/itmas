using Itmas3.Application.Abstractions.Identity;
using Itmas3.Application.Alerts.Queries;
using Itmas3.Application.Common;
using Itmas3.Application.Common.Exceptions;

namespace Itmas3.Application.Alerts;

/// <summary>Shared by the use cases of a person's inbox: who they are and which sources they may see (RF-8).</summary>
internal static class AlertInbox
{
    public static Guid UserId(ICurrentUser user) =>
        user.ApplicationUserId ?? throw new InvalidOperationException("The caller has no application user.");

    public static string[] Keys(IReadOnlyList<AlertSource> sources) => [.. sources.Select(source => source.Key)];

    /// <summary>A source that is not visible is treated as no match, so the filter does not reveal which sources exist.</summary>
    public static bool IsHidden(AlertFilter filter, string[] keys) => filter.Source is { } source && !keys.Contains(source);
}

public sealed class ListAlertsHandler(IAlertVisibility visibility, IAlertQueries queries, ICurrentUser user)
{
    public async Task<PagedResult<AlertView>> HandleAsync(AlertFilter filter, PageRequest page, CancellationToken ct)
    {
        var keys = AlertInbox.Keys(await visibility.VisibleSourcesAsync(ct));
        if (keys.Length == 0 || AlertInbox.IsHidden(filter, keys))
        {
            return new PagedResult<AlertView>([], page.Page, page.PageSize, 0);
        }

        return await queries.ListAsync(keys, AlertInbox.UserId(user), filter, page, ct);
    }
}

public sealed class CountUnreadAlertsHandler(IAlertVisibility visibility, IAlertQueries queries, ICurrentUser user)
{
    public async Task<int> HandleAsync(CancellationToken ct)
    {
        var keys = AlertInbox.Keys(await visibility.VisibleSourcesAsync(ct));
        return keys.Length == 0 ? 0 : await queries.CountUnreadAsync(keys, AlertInbox.UserId(user), ct);
    }
}

public sealed class ListAlertSourcesHandler(IAlertVisibility visibility)
{
    public Task<IReadOnlyList<AlertSource>> HandleAsync(CancellationToken ct) => visibility.VisibleSourcesAsync(ct);
}

/// <summary>Marks one alert read or unread for the caller. An invisible or missing alert is a 404 (RN-4); a resolved one can still be marked.</summary>
public sealed class MarkAlertReadHandler(
    IAlertVisibility visibility, IAlertQueries queries, IAlertReadStore store, ICurrentUser user, TimeProvider clock)
{
    public async Task HandleAsync(Guid alertId, bool read, CancellationToken ct)
    {
        var keys = AlertInbox.Keys(await visibility.VisibleSourcesAsync(ct));
        if (keys.Length == 0 || !await queries.IsVisibleAsync(alertId, keys, ct))
        {
            throw new NotFoundException($"Alert {alertId} does not exist.");
        }

        var userId = AlertInbox.UserId(user);
        if (read)
        {
            await store.MarkReadAsync(alertId, userId, clock.GetUtcNow(), ct);
        }
        else
        {
            await store.MarkUnreadAsync(alertId, userId, ct);
        }
    }
}

/// <summary>Reads every visible alert that meets the filter, only for the caller (RN-4). Returns how many it marked.</summary>
public sealed class MarkAllAlertsReadHandler(IAlertVisibility visibility, IAlertReadStore store, ICurrentUser user, TimeProvider clock)
{
    public async Task<int> HandleAsync(AlertFilter filter, CancellationToken ct)
    {
        var keys = AlertInbox.Keys(await visibility.VisibleSourcesAsync(ct));
        if (keys.Length == 0 || AlertInbox.IsHidden(filter, keys))
        {
            return 0;
        }

        return await store.MarkAllReadAsync(keys, AlertInbox.UserId(user), filter, clock.GetUtcNow(), ct);
    }
}
