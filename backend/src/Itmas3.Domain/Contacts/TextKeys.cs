using System.Text;

namespace Itmas3.Domain.Contacts;

/// <summary>
/// Comparison keys of the contacts module (SPEC-0013 RF-3, RN-3 to RN-5, RN-7). The API runs with <c>InvariantGlobalization</c>,
/// so accents are removed with a fixed table (Latin-1 and Latin Extended-A, plus the combining marks) instead of
/// <c>string.Normalize</c>. The invisible marks of pasted text are dropped, also from what is searched. Each character becomes at most one: a key is never longer than its text and always fits its column.
/// </summary>
public static class TextKeys
{
    // One replacement per character, in code point order.
    private const string Latin1 =            // U+00C0..U+00FF
        "aaaaaaaceeeeiiiidnooooo×ouuuuyts" +
        "aaaaaaaceeeeiiiidnooooo÷ouuuuyty";

    private const string LatinExtendedA =    // U+0100..U+017F
        "aaaaaacccccccc" +                   // A C
        "ddddeeeeeeeeee" +                   // D E
        "gggggggghhhh" +                     // G H
        "iiiiiiiiiiiijj" +                   // I IJ J
        "kkkllllllllll" +                    // K L
        "nnnnnnnnnoooooooo" +                // N O OE
        "rrrrrrssssssss" +                   // R S
        "ttttttuuuuuuuuuuuu" +               // T U
        "wwyyyzzzzzzs";                      // W Y Z, long s

    private const char FirstCombiningMark = '̀';
    private const char LastCombiningMark = 'ͯ';

    /// <summary>Lowercase and without accents; spaces and punctuation stay.</summary>
    public static string Fold(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Build(value, static _ => true);
    }

    /// <summary><see cref="Fold"/> without white space: contact names, areas and Excel headers.</summary>
    public static string Compact(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Build(value, static c => !char.IsWhiteSpace(c));
    }

    /// <summary>Identity of a customer (RN-3): <see cref="Compact"/> without dots or commas.</summary>
    public static string Customer(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Build(value, static c => !char.IsWhiteSpace(c) && c is not ('.' or ','));
    }

    /// <summary>Only the digits 0-9 (RN-7).</summary>
    public static string Digits(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return string.Concat(value.Where(char.IsAsciiDigit));
    }

    private static string Build(string value, Func<char, bool> keep)
    {
        var builder = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            var c = value[index];
            if (c is not (>= FirstCombiningMark and <= LastCombiningMark) && !ContactText.IsInvisible(c) && !IsInvalid(value, index) && keep(c))
            {
                builder.Append(FoldCharacter(c));
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// A control character that is not white space, or half of a pair of surrogates. No stored text has them, but a search or an
    /// Excel cell can, and PostgreSQL rejects the whole query.
    /// </summary>
    private static bool IsInvalid(string value, int index)
    {
        var c = value[index];
        return char.IsHighSurrogate(c) ? index + 1 == value.Length || !char.IsLowSurrogate(value[index + 1])
            : char.IsLowSurrogate(c) ? index == 0 || !char.IsHighSurrogate(value[index - 1])
            : char.IsControl(c) && !char.IsWhiteSpace(c);
    }

    private static char FoldCharacter(char c) => c switch
    {
        >= 'À' and <= 'ÿ' => Latin1[c - 'À'],
        >= 'Ā' and <= 'ſ' => LatinExtendedA[c - 'Ā'],
        _ => char.ToLowerInvariant(c),
    };
}
