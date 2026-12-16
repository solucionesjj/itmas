namespace Itmas3.Domain.Alerts;

/// <summary>Read model of <c>alert_reads</c>: a person has read an alert. Written with SQL.</summary>
public sealed class AlertRead
{
    private AlertRead()
    {
    }

    public Guid AlertId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset ReadAt { get; private set; }
}
