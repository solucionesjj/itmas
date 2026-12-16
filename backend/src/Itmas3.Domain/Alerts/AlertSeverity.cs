namespace Itmas3.Domain.Alerts;

/// <summary>Severity scale of an alert (SPEC-0012), from the most to the least serious.</summary>
public enum AlertSeverity
{
    Critical,
    High,
    Medium,
    Low,
    Info,
}
