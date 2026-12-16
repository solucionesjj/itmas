using Itmas3.Application.Alerts;
using Microsoft.Extensions.Options;

namespace Itmas3.Api.Alerts;

/// <summary>Composition of the alert center in the API: options and the daily purge (SPEC-0012).</summary>
internal static class AlertsModuleSetup
{
    public static IServiceCollection AddAlertsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AlertsOptions>()
            .Bind(configuration.GetSection(AlertsOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton(serviceProvider =>
            new AlertSettings { RetentionDays = serviceProvider.GetRequiredService<IOptions<AlertsOptions>>().Value.RetentionDays });

        services.AddHostedService<AlertsRetentionService>();
        return services;
    }
}
