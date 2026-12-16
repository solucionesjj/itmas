using System.Text.RegularExpressions;
using Itmas3.Domain.Common;

namespace Itmas3.Domain.Alerts;

/// <summary>Keys and re-notify interval of the alert publisher (SPEC-0012 RN-1, RN-5).</summary>
public static partial class AlertRules
{
    public const int MaxDedupKeyLength = 300;

    public static readonly TimeSpan MinimumRenotifyInterval = TimeSpan.FromHours(1);

    /// <summary>Source key of a module. An invalid one is a programming error, not bad user data (RF-5).</summary>
    public static string SourceKey(string key) =>
        key is not null && SourcePattern().IsMatch(key)
            ? key
            : throw new ArgumentException("The alert source key must match ^[a-z][a-z0-9-]{1,40}$.", nameof(key));

    public static string DedupKey(string? key)
    {
        var trimmed = (key ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            throw new DomainException("La clave de deduplicación de la alerta es obligatoria.");
        }

        if (trimmed.Length > MaxDedupKeyLength)
        {
            throw new DomainException($"La clave de deduplicación supera la longitud máxima de {MaxDedupKeyLength} caracteres.");
        }

        return trimmed.Any(char.IsControl)
            ? throw new DomainException("La clave de deduplicación contiene caracteres no permitidos.")
            : trimmed;
    }

    public static TimeSpan? RenotifyInterval(TimeSpan? value) =>
        value is { } interval && interval < MinimumRenotifyInterval
            ? throw new DomainException("El intervalo para volver a avisar debe ser de al menos 1 hora.")
            : value;

    [GeneratedRegex(@"^[a-z][a-z0-9-]{1,40}\z")]
    private static partial Regex SourcePattern();
}
