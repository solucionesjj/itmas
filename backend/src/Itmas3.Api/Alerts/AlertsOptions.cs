using System.ComponentModel.DataAnnotations;

namespace Itmas3.Api.Alerts;

/// <summary>Configuration section <c>Alerts</c> (SPEC-0012 §12.2).</summary>
internal sealed class AlertsOptions
{
    public const string SectionName = "Alerts";

    [Range(1, 3650)]
    public int RetentionDays { get; set; } = Application.Alerts.AlertSettings.DefaultRetentionDays;
}
