using System.Text.RegularExpressions;
using Itmas3.Domain.Common;

namespace Itmas3.Domain.Contacts;

/// <summary>
/// Phone numbers (SPEC-0013 RN-6). The number is kept as it was written; the number to dial is the <c>+</c>, if any, and the
/// digits, without the extension. The country code is never guessed.
/// </summary>
public static partial class PhoneNumber
{
    public const int MaxLength = 40;

    private const int MinDigits = 3;
    private const int MaxDigits = 15;

    /// <summary>The clean number, or null when it is empty. <paramref name="field"/> starts the error messages.</summary>
    public static string? Normalize(string? value, string field)
    {
        var number = ContactText.OptionalLine(value, MaxLength, field);
        return number is null || Parse(number) is not null
            ? number
            : throw new DomainException(
                $"{field} no es válido. Escribe un solo número, con espacios, guiones, paréntesis, + al inicio y, si la tiene, la extensión al final (ext. 12).");
    }

    /// <summary>The number to dial of a normalized number, for example <c>+573000000001</c>.</summary>
    public static string Dial(string number) => ParseValid(number).Dial;

    /// <summary>Whether two normalized numbers dial the same and have the same extension.</summary>
    public static bool AreSame(string a, string b) => ParseValid(a) == ParseValid(b);

    private static Parts ParseValid(string number)
    {
        ArgumentNullException.ThrowIfNull(number);
        return Parse(number) ?? throw new ArgumentException("The phone number is not normalized.", nameof(number));
    }

    private static Parts? Parse(string number)
    {
        var match = Pattern().Match(number);
        if (!match.Success)
        {
            return null;
        }

        var digits = TextKeys.Digits(match.Groups["body"].Value);
        return digits.Length is >= MinDigits and <= MaxDigits
            ? new Parts((match.Groups["plus"].Success ? "+" : string.Empty) + digits, match.Groups["extension"].Value)
            : null;
    }

    // The + only goes before the first digit, also inside the parentheses of the country code.
    [GeneratedRegex(
        @"^[ ().-]*(?<plus>\+)?(?<body>[0-9 ().-]*?) ?(?:(?:ext\.?|x) ?(?<extension>[0-9]{1,6}))?\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex Pattern();

    private sealed record Parts(string Dial, string Extension);
}
