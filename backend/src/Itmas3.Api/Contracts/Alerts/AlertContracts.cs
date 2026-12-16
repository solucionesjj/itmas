using System.ComponentModel.DataAnnotations;
using Itmas3.Application.Alerts;
using Itmas3.Application.Alerts.Queries;
using Itmas3.Domain.Alerts;

namespace Itmas3.Api.Contracts.Alerts;

/// <summary>Shared rules of the alerts contract (SPEC-0012 §12.1). Severity and state travel as lowercase text.</summary>
public static class AlertsContract
{
    public const string SeverityPattern = "^(critical|high|medium|low|info)$";

    public const string StatePattern = "^(unread|all|resolved)$";

    /// <summary>Longest source key, as <c>AlertRules.SourceKey</c> allows (one letter and up to 40 more).</summary>
    public const int MaxSourceLength = 41;

    /// <summary>Keeps the offset of a page inside the range of an integer.</summary>
    public const int MaxPage = 1_000_000;

    public static AlertFilter Filter(string? source, string? severity, string? state) => new(
        string.IsNullOrEmpty(source) ? null : source,
        severity is null ? null : Enum.Parse<AlertSeverity>(severity, ignoreCase: true),
        state is null ? AlertState.Unread : Enum.Parse<AlertState>(state, ignoreCase: true));
}

public sealed record AlertResponse(
    Guid Id,
    string Source,
    string SourceName,
    string Type,
    string Severity,
    string Title,
    string Message,
    string? Link,
    DateTimeOffset CreatedAt,
    DateTimeOffset NotifiedAt,
    int NotifyCount,
    bool Read,
    DateTimeOffset? ResolvedAt)
{
    public static AlertResponse Of(AlertView view) => new(
        view.Id, view.Source, view.SourceName, view.Type, view.Severity.ToString().ToLowerInvariant(), view.Title, view.Message,
        view.Link, view.CreatedAt, view.NotifiedAt, view.NotifyCount, view.Read, view.ResolvedAt);
}

public sealed record UnreadCountResponse(int Count);

public sealed record AlertSourceResponse(string Key, string Name)
{
    public static AlertSourceResponse Of(AlertSource source) => new(source.Key, source.DisplayName);
}

/// <summary>POST /api/v1/alerts/read-all. Every field is optional; the state defaults to <c>unread</c>.</summary>
public sealed record ReadAllRequest(
    [StringLength(AlertsContract.MaxSourceLength)] string? Source,
    [RegularExpression(AlertsContract.SeverityPattern)] string? Severity,
    [RegularExpression(AlertsContract.StatePattern)] string? State);

public sealed record ReadAllResponse(int Marked);
