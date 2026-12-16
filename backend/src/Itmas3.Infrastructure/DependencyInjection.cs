using Itmas3.Application.Agenda.Abstractions;
using Itmas3.Application.Agenda.Queries;
using Itmas3.Application.Authorization.Abstractions;
using Itmas3.Application.Authorization.Queries;
using Itmas3.Application.Contacts.Abstractions;
using Itmas3.Application.Contacts.Import;
using Itmas3.Application.Contacts.Queries;
using Itmas3.Application.Inventory.Abstractions;
using Itmas3.Application.Inventory.Queries;
using Itmas3.Application.SqlAudit.Abstractions;
using Itmas3.Application.SqlAudit.Queries;
using Itmas3.Infrastructure.Agenda;
using Itmas3.Infrastructure.Alerts;
using Itmas3.Application.Alerts;
using Itmas3.Application.Alerts.Queries;
using Itmas3.Infrastructure.Authorization;
using Itmas3.Infrastructure.Contacts;
using Itmas3.Infrastructure.HealthChecks;
using Itmas3.Infrastructure.Inventory;
using Itmas3.Infrastructure.Persistence;
using Itmas3.Infrastructure.SqlAudit;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Itmas3.Infrastructure;

public static class DependencyInjection
{
    public const string DataProtectionApplicationName = "itmas3";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddDbContext<AppDbContext>((serviceProvider, builder) =>
            DbContextConfigurator.Configure(
                builder,
                serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value.BuildConnectionString()));

        // Key ring persisted in PostgreSQL so authentication cookies survive restarts and scale-out.
        // Production hardening (key encryption at rest) is described in SECURITY.md.
        services.AddDataProtection()
            .SetApplicationName(DataProtectionApplicationName)
            .PersistKeysToDbContext<AppDbContext>();

        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>(name: "postgresql", tags: [HealthCheckTags.Ready]);

        // Authorization (SPEC-0001, ADR-0008)
        services.AddMemoryCache();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IPolicyRepository, PolicyRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();
        services.AddScoped<IAuthorizationUnitOfWork, AuthorizationUnitOfWork>();
        services.AddScoped<IAuthorizationSnapshotProvider, AuthorizationSnapshotProvider>();
        services.AddScoped<IAuthorizationQueries, AuthorizationQueries>();

        // Inventory (SPEC-0002, SPEC-0003)
        services.AddScoped<IDeviceRepository, DeviceRepository>();
        services.AddScoped<IInventoryReportRepository, InventoryReportRepository>();
        services.AddScoped<IInventoryUnitOfWork, InventoryUnitOfWork>();
        services.AddScoped<IInventoryQueries, InventoryQueries>();

        // SQL access audit (SPEC-0005)
        services.AddScoped<ISqlInstanceRepository, SqlInstanceRepository>();
        services.AddScoped<ISqlSnapshotReceiptRepository, SqlSnapshotReceiptRepository>();
        services.AddScoped<ISqlAccountRepository, SqlAccountRepository>();
        services.AddScoped<ISqlAccessItemStore, SqlAccessItemStore>();
        services.AddScoped<ISqlAccessChangeRepository, SqlAccessChangeRepository>();
        services.AddScoped<ISqlAuditUnitOfWork, SqlAuditUnitOfWork>();
        services.AddScoped<ISqlAuditQueries, SqlAuditQueries>();

        // Infrastructure agenda (SPEC-0006). AgendaSettings and IOutlookCalendarGateway are registered by the API module.
        services.AddScoped<IEventTypeRepository, EventTypeRepository>();
        services.AddScoped<IAgendaEventRepository, AgendaEventRepository>();
        services.AddScoped<IEventSeriesRepository, EventSeriesRepository>();
        services.AddScoped<IAgendaTagRepository, AgendaTagRepository>();
        services.AddScoped<IAgendaDirectory, AgendaDirectory>();
        services.AddScoped<IAgendaUnitOfWork, AgendaUnitOfWork>();
        services.AddScoped<IAgendaQueries, AgendaQueries>();

        // Emergency contacts of the customers (SPEC-0013)
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IContactRepository, ContactRepository>();
        services.AddScoped<IContactsUnitOfWork, ContactsUnitOfWork>();
        services.AddScoped<IContactQueries, ContactQueries>();
        services.AddSingleton<IContactWorkbook, OpenXmlContactWorkbook>();

        // Alert center (SPEC-0012)
        services.AddScoped<IAlertPublisher, SqlAlertPublisher>();
        services.AddScoped<IAlertQueries, AlertQueries>();
        services.AddScoped<IAlertReadStore, AlertReadStore>();

        return services;
    }
}
