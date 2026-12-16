using System.Text;
using Itmas3.Domain.Common;

namespace Itmas3.Domain.Contacts;

/// <summary>
/// Cleaning and validation of the texts of the contacts module (SPEC-0013 RN-2). Text pasted from Windows, WhatsApp or Excel
/// often carries hard spaces and invisible direction marks: they are removed instead of rejecting the value.
/// Messages are shown to API clients (HTTP 422).
/// </summary>
internal static class ContactText
{
    /// <summary>Required single-line text.</summary>
    public static string RequiredLine(string? value, int maxLength, string field) =>
        OptionalLine(value, maxLength, field) ?? throw new DomainException($"{field} es obligatorio.");

    /// <summary>Optional single-line text: null when empty, otherwise trimmed, with single spaces and without control characters.</summary>
    public static string? OptionalLine(string? value, int maxLength, string field)
    {
        var trimmed = WithoutInvisibles(value).Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        RejectControls(trimmed, static _ => false, field);
        return WithinLength(SingleSpaced(trimmed), maxLength, field);
    }

    /// <summary>Optional multi-line text: keeps its inner spaces and admits line breaks and tabs.</summary>
    public static string? OptionalText(string? value, int maxLength, string field)
    {
        var trimmed = WithoutInvisibles(value).Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        RejectControls(trimmed, static c => c is '\n' or '\r' or '\t', field);
        return WithinLength(trimmed, maxLength, field);
    }

    private static string WithoutInvisibles(string? value) =>
        value is null || !value.Any(IsInvisible) ? value ?? string.Empty : string.Concat(value.Where(c => !IsInvisible(c)));

    /// <summary>Zero width space, direction marks and isolates, word joiner and byte order mark.</summary>
    internal static bool IsInvisible(char c) =>
        c is '​' or '‎' or '‏' or (>= '‪' and <= '‮') or '⁠' or (>= '⁦' and <= '⁩') or '﻿';

    // A surrogate without its pair is not valid text: PostgreSQL would reject it.
    private static void RejectControls(string value, Func<char, bool> allowed, string field)
    {
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                i++;
                continue;
            }

            if (char.IsSurrogate(c) || (char.IsControl(c) && !allowed(c)))
            {
                throw new DomainException($"{field} contiene caracteres no permitidos.");
            }
        }
    }

    private static string SingleSpaced(string trimmed)
    {
        var builder = new StringBuilder(trimmed.Length);
        var afterSpace = false;
        foreach (var c in trimmed)
        {
            var isSpace = char.IsWhiteSpace(c);
            if (!isSpace)
            {
                builder.Append(c);
            }
            else if (!afterSpace)
            {
                builder.Append(' ');
            }

            afterSpace = isSpace;
        }

        return builder.ToString();
    }

    private static string WithinLength(string value, int maxLength, string field) =>
        value.Length <= maxLength
            ? value
            : throw new DomainException($"{field} supera la longitud máxima de {maxLength} caracteres.");
}
