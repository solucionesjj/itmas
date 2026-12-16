using Itmas3.Domain.Common;

namespace Itmas3.Domain.Alerts;

/// <summary>Read model of the <c>alerts</c> table. It is written with SQL by the publisher, never through this type.</summary>
public sealed class Alert : Entity<Guid>
{
    private Alert()
        : base(Guid.Empty)
    {
    }

    public string Source { get; private set; } = string.Empty;

    public string Type { get; private set; } = string.Empty;

    public AlertSeverity Severity { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public string? Link { get; private set; }

    public string DedupKey { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset NotifiedAt { get; private set; }

    public int NotifyCount { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }
}
