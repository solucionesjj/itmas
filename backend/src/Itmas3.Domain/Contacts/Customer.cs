using System.Text;
using Itmas3.Domain.Common;

namespace Itmas3.Domain.Contacts;

/// <summary>
/// A customer whose contacts are kept (SPEC-0013 RN-3). Its <see cref="NameKey"/> identifies it: the use case checks that it is
/// unique and the database enforces it.
/// </summary>
public sealed class Customer : Entity<Guid>
{
    public const int MaxNameLength = 150;

    private const string NameField = "El nombre del cliente";

    private Customer(Guid id, string name, string nameKey, DateTimeOffset createdAt)
        : base(id)
    {
        Name = name;
        NameKey = nameKey;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        Revision = 1;
    }

    public string Name { get; private set; }

    public string NameKey { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Incremented on every change; used for optimistic concurrency (ETag).</summary>
    public int Revision { get; private set; }

    public static Customer Create(string? name, DateTimeOffset now)
    {
        var valid = ValidName(name);
        return new Customer(Guid.CreateVersion7(now), valid, TextKeys.Customer(valid), now);
    }

    /// <summary>Changes the name. Returns false when the spelling does not change.</summary>
    public bool Rename(string? name, DateTimeOffset now)
    {
        var valid = ValidName(name);
        if (string.Equals(valid, Name, StringComparison.Ordinal))
        {
            return false;
        }

        Name = valid;
        NameKey = TextKeys.Customer(valid);
        UpdatedAt = now;
        Revision++;
        return true;
    }

    /// <summary>The clean name. Throws when it is empty, too long or has no letter or digit.</summary>
    public static string ValidName(string? name)
    {
        var valid = ContactText.RequiredLine(name, MaxNameLength, NameField);
        return valid.EnumerateRunes().Any(Rune.IsLetterOrDigit)
            ? valid
            : throw new DomainException($"{NameField} debe tener al menos una letra o un número.");
    }
}
