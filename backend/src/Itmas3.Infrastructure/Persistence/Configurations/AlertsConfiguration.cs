using Itmas3.Domain.Alerts;
using Itmas3.Domain.Authorization;
using Itmas3.Infrastructure.Alerts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Itmas3.Infrastructure.Persistence.Configurations;

/// <summary>
/// Persistence of the alert center (SPEC-0012 §13). Both tables are written with SQL by the publisher and the read store;
/// the entities only serve queries. The severity is stored as lowercase text, the same form the API uses.
/// </summary>
internal sealed class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> builder)
    {
        builder.ToTable("alerts", table =>
        {
            table.HasCheckConstraint("ck_alerts_notify_count", "notify_count >= 1");
            table.HasCheckConstraint("ck_alerts_severity", "severity IN ('critical','high','medium','low','info')");
        });
        builder.HasKey(alert => alert.Id);
        builder.Property(alert => alert.Id).ValueGeneratedNever();
        builder.Property(alert => alert.Source).HasMaxLength(41).IsRequired();
        builder.Property(alert => alert.Type).HasMaxLength(AlertContent.MaxTypeLength).IsRequired();
        builder.Property(alert => alert.Severity).HasMaxLength(8).IsRequired()
            .HasConversion(new ValueConverter<AlertSeverity, string>(
                severity => SqlAlertPublisher.SeverityText(severity),
                text => Enum.Parse<AlertSeverity>(text, true)));
        builder.Property(alert => alert.Title).HasMaxLength(AlertContent.MaxTitleLength).IsRequired();
        builder.Property(alert => alert.Message).HasMaxLength(AlertContent.MaxMessageLength).IsRequired();
        builder.Property(alert => alert.Link).HasMaxLength(AlertContent.MaxLinkLength);
        builder.Property(alert => alert.DedupKey).HasMaxLength(AlertRules.MaxDedupKeyLength).IsRequired();

        builder.HasIndex(alert => new { alert.Source, alert.DedupKey }).IsUnique().HasFilter("resolved_at IS NULL")
            .HasDatabaseName("ux_alerts_open_dedup");
        builder.HasIndex(alert => new { alert.Source, alert.NotifiedAt }).IsDescending(false, true)
            .HasDatabaseName("ix_alerts_source_notified");
        builder.HasIndex(alert => alert.ResolvedAt).HasFilter("resolved_at IS NOT NULL")
            .HasDatabaseName("ix_alerts_resolved");
    }
}

internal sealed class AlertReadConfiguration : IEntityTypeConfiguration<AlertRead>
{
    public void Configure(EntityTypeBuilder<AlertRead> builder)
    {
        builder.ToTable("alert_reads");
        builder.HasKey(read => new { read.AlertId, read.UserId });
        builder.HasOne<Alert>().WithMany().HasForeignKey(read => read.AlertId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(read => read.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
