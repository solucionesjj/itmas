using System.Text;
using System.Text.RegularExpressions;
using Itmas3.Domain.Common;

namespace Itmas3.Domain.Alerts;

/// <summary>
/// Validated content of an alert (SPEC-0012 RN-1). Messages are for the module's log: the publisher port
/// receives no data about people.
/// </summary>
public sealed partial record AlertContent
{
    public const int MaxTitleLength = 200;
    public const int MaxMessageLength = 2000;
    public const int MaxLinkLength = 500;
    public const int MaxTypeLength = 80;

    private AlertContent(string type, AlertSeverity severity, string title, string message, string? link)
    {
        Type = type;
        Severity = severity;
        Title = title;
        Message = message;
        Link = link;
    }

    public string Type { get; }

    public AlertSeverity Severity { get; }

    public string Title { get; }

    public string Message { get; }

    public string? Link { get; }

    public static AlertContent Create(string? type, AlertSeverity severity, string? title, string? message, string? link)
    {
        var validType = type is not null && TypePattern().IsMatch(type)
            ? type
            : throw new DomainException("El tipo de la alerta no es válido.");

        if (!Enum.IsDefined(severity))
        {
            throw new DomainException("La severidad de la alerta no es válida.");
        }

        var validTitle = (title ?? string.Empty).Trim();
        if (validTitle.Length == 0)
        {
            throw new DomainException("El título de la alerta es obligatorio.");
        }

        var validMessage = (message ?? string.Empty).Trim();
        if (validMessage.Length == 0)
        {
            throw new DomainException("El mensaje de la alerta es obligatorio.");
        }

        Check(validTitle, MaxTitleLength, "El título", static _ => false);
        Check(validMessage, MaxMessageLength, "El mensaje", static c => c is '\n' or '\t');

        return new AlertContent(validType, severity, validTitle, validMessage, ValidLink(link));
    }

    private static void Check(string value, int maxLength, string field, Func<char, bool> allowedControl)
    {
        if (value.Length > maxLength)
        {
            throw new DomainException($"{field} supera la longitud máxima de {maxLength} caracteres.");
        }

        if (value.Any(c => char.IsControl(c) && !allowedControl(c)))
        {
            throw new DomainException($"{field} contiene caracteres no permitidos.");
        }
    }

    private static string? ValidLink(string? link)
    {
        var trimmed = link?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        var valid = trimmed.Length <= MaxLinkLength
            && trimmed[0] == '/'
            && (trimmed.Length == 1 || trimmed[1] is not ('/' or '\\'))
            && !trimmed.Any(c => c == '\\' || char.IsWhiteSpace(c) || char.IsControl(c))
            && HasValidPercentEncoding(trimmed);

        return valid
            ? trimmed
            : throw new DomainException("El enlace de la alerta debe ser una ruta de ITMas que empiece por /.");
    }

    /// <summary>
    /// Every % must be followed by two hex digits and the escaped bytes must be strict UTF-8; otherwise the Angular URL
    /// parser throws when it decodes the link.
    /// </summary>
    private static bool HasValidPercentEncoding(string link)
    {
        var bytes = new List<byte>();
        var decoder = new UTF8Encoding(false, true);
        for (var index = 0; index < link.Length; index++)
        {
            if (link[index] == '%')
            {
                if (index + 2 >= link.Length)
                {
                    return false;
                }

                if (!Uri.IsHexDigit(link[index + 1]) || !Uri.IsHexDigit(link[index + 2]))
                {
                    return false;
                }

                bytes.Add(Convert.ToByte(link.Substring(index + 1, 2), 16));
                index += 2;
                continue;
            }

            if (!IsDecodable(decoder, bytes))
            {
                return false;
            }

            bytes.Clear();
        }

        return IsDecodable(decoder, bytes);
    }

    private static bool IsDecodable(UTF8Encoding decoder, List<byte> bytes)
    {
        try
        {
            _ = decoder.GetString(bytes.ToArray());
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    [GeneratedRegex(@"^[a-z][a-z0-9.-]{0,79}\z")]
    private static partial Regex TypePattern();
}
