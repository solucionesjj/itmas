using Itmas3.Application.Authorization;
using Itmas3.Domain.Alerts;
using Microsoft.Extensions.DependencyInjection;

namespace Itmas3.Application.Alerts;

/// <summary>A module that publishes alerts (SPEC-0012 RF-5). Seeing its alerts requires <see cref="Permission"/>.</summary>
public sealed record AlertSource(string Key, string DisplayName, string Description)
{
    public string Permission => $"alerts.{Key}.read";
}

public interface IAlertSourceRegistry
{
    IReadOnlyList<AlertSource> All { get; }

    AlertSource? Find(string key);
}

public static class AlertSourceRegistration
{
    public const string PermissionCategory = "Alertas";

    /// <summary>
    /// Registers a source of alerts. The registry itself is registered by AddApplication, so an application without sources starts. Fails at startup with an invalid or repeated key, so a module cannot publish
    /// under a name nobody can be granted.
    /// </summary>
    public static IServiceCollection AddAlertSource(this IServiceCollection services, string key, string displayName, string description)
    {
        var source = new AlertSource(AlertRules.SourceKey(key), displayName, description);
        if (services.Any(item => item.ServiceType == typeof(AlertSource) && item.ImplementationInstance is AlertSource existing && existing.Key == source.Key))
        {
            throw new InvalidOperationException($"La fuente de alertas «{source.Key}» ya está registrada.");
        }

        services.AddSingleton(source);
        return services;
    }
}

internal sealed class AlertSourceRegistry(IEnumerable<AlertSource> sources) : IAlertSourceRegistry
{
    private readonly IReadOnlyList<AlertSource> _all = [.. sources.OrderBy(source => source.Key, StringComparer.Ordinal)];

    public IReadOnlyList<AlertSource> All => _all;

    public AlertSource? Find(string key) => _all.FirstOrDefault(source => source.Key == key);
}

/// <summary>Declares the read permission of every registered source (one provider for all of them).</summary>
internal sealed class AlertSourcePermissionDefinitions(IEnumerable<AlertSource> sources) : IPermissionDefinitionProvider
{
    public IEnumerable<PermissionDeclaration> GetPermissions() =>
        sources.Select(source => new PermissionDeclaration(
            source.Permission,
            $"Ver las alertas de {source.DisplayName}",
            source.Description,
            AlertSourceRegistration.PermissionCategory));
}
