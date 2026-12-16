namespace Itmas3.Application.Alerts;

/// <summary>Runtime settings of the alert center, bound from the <c>Alerts</c> section by the API (SPEC-0012 §12.2).</summary>
public sealed class AlertSettings
{
    public const int DefaultRetentionDays = 180;

    /// <summary>Days an alert is kept after its module resolved it (RF-16). Alerts that are not resolved are never purged.</summary>
    public int RetentionDays { get; init; } = DefaultRetentionDays;
}
