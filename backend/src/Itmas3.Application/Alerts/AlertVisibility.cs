using Itmas3.Application.Abstractions.Authorization;
using Itmas3.Application.Abstractions.Identity;

namespace Itmas3.Application.Alerts;

/// <summary>
/// The sources whose alerts the caller may see. It is evaluated on every call, never cached beyond the request, so a change
/// of permissions applies at once (SPEC-0012 RF-8, §10.4).
/// </summary>
public interface IAlertVisibility
{
    Task<IReadOnlyList<AlertSource>> VisibleSourcesAsync(CancellationToken ct);
}

internal sealed class AlertVisibility(IAlertSourceRegistry registry, IPermissionEvaluator permissions, ICurrentUser user) : IAlertVisibility
{
    public async Task<IReadOnlyList<AlertSource>> VisibleSourcesAsync(CancellationToken ct)
    {
        var visible = new List<AlertSource>();
        foreach (var source in registry.All)
        {
            if (await permissions.IsGrantedAsync(user, source.Permission, ct))
            {
                visible.Add(source);
            }
        }

        return visible;
    }
}
