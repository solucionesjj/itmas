using Itmas3.Domain.Common;

namespace Itmas3.Domain.Agenda;

/// <summary>The address rule of the agenda (SPEC-0008 RF-2b, ADR-0023 decision 4): the strict rule of <see cref="EmailAddress"/>.</summary>
public static class AgendaEmail
{
    public const int MaxLength = EmailAddress.MaxLength;

    /// <summary>The normalized address, or null when it does not follow the rule.</summary>
    public static string? Normalize(string? address) => EmailAddress.Normalize(address);

    /// <summary>Whether <paramref name="address"/> follows the rule.</summary>
    public static bool IsValid(string? address) => EmailAddress.IsValid(address);

    /// <summary>The domain of a normalized address.</summary>
    public static string DomainOf(string normalizedAddress) => EmailAddress.DomainOf(normalizedAddress);
}
