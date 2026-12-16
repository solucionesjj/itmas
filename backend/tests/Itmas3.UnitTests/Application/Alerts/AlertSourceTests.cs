using Itmas3.Application;
using Itmas3.Application.Alerts;
using Itmas3.Application.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Itmas3.UnitTests.Application.Alerts;

/// <summary>SPEC-0012 RF-5, RF-7: registration of the alert sources and their permissions.</summary>
public sealed class AlertSourceTests
{
    [Fact]
    public void An_application_without_sources_has_an_empty_registry()
    {
        using var provider = new ServiceCollection().AddApplication().BuildServiceProvider();

        var registry = provider.GetRequiredService<IAlertSourceRegistry>();

        Assert.Empty(registry.All);
        Assert.Null(registry.Find("test"));
        Assert.DoesNotContain(
            provider.GetServices<IPermissionDefinitionProvider>().SelectMany(item => item.GetPermissions()),
            item => item.Name.StartsWith("alerts.", StringComparison.Ordinal));
    }

    [Fact]
    public void A_source_declares_exactly_its_permission()
    {
        using var provider = new ServiceCollection().AddApplication()
            .AddAlertSource("security-scans", "Escaneos de seguridad", "Alertas de los escaneos.")
            .BuildServiceProvider();

        var declaration = Assert.Single(
            provider.GetServices<IPermissionDefinitionProvider>().SelectMany(item => item.GetPermissions()),
            item => item.Name.StartsWith("alerts.", StringComparison.Ordinal));

        Assert.Equal("alerts.security-scans.read", declaration.Name);
        Assert.Equal("Ver las alertas de Escaneos de seguridad", declaration.DisplayName);
        Assert.Equal("Alertas de los escaneos.", declaration.Description);
        Assert.Equal("Alertas", declaration.Category);
        Assert.Equal("security-scans", provider.GetRequiredService<IAlertSourceRegistry>().Find("security-scans")?.Key);
    }

    [Fact]
    public void A_repeated_key_fails_at_registration() =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddAlertSource("test", "Uno", "Uno.")
            .AddAlertSource("test", "Dos", "Dos."));

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("Test")]
    [InlineData("1abc")]
    [InlineData("a")]
    [InlineData("with space")]
    public void An_invalid_key_fails_at_registration(string key) =>
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddAlertSource(key, "Nombre", "Descripción."));
}
