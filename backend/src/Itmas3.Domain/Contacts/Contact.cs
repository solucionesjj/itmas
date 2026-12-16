using Itmas3.Domain.Common;

namespace Itmas3.Domain.Contacts;

/// <summary>
/// A person to call or write to in a customer (SPEC-0013 RN-1). Its name is unique inside the customer (RN-4): the use case
/// checks it and the database enforces it.
/// </summary>
public sealed class Contact : Entity<Guid>
{
    private Contact(Guid id, Guid customerId, string name, string nameKey, string searchText, DateTimeOffset createdAt)
        : base(id)
    {
        CustomerId = customerId;
        Name = name;
        NameKey = nameKey;
        SearchText = searchText;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        Revision = 1;
    }

    public Guid CustomerId { get; private set; }

    public string Name { get; private set; }

    public string NameKey { get; private set; }

    public string? Position { get; private set; }

    public string? Area { get; private set; }

    public string? AreaKey { get; private set; }

    public string? Email { get; private set; }

    public string? PrimaryPhone { get; private set; }

    public string? SecondaryPhone { get; private set; }

    public string? WhatsApp { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>
    /// What the search compares (RF-3): one line per field, without accents, plus the digits of the phones and the WhatsApp.
    /// The name of the customer is not here, so that renaming a customer does not rewrite its contacts.
    /// </summary>
    public string SearchText { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Incremented on every change; used for optimistic concurrency (ETag).</summary>
    public int Revision { get; private set; }

    public static Contact Create(Guid customerId, ContactDetails details, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);
        var contact = new Contact(Guid.CreateVersion7(now), customerId, details.Name, details.NameKey, string.Empty, now);
        contact.Apply(details);
        return contact;
    }

    /// <summary>Changes the data and the customer. Returns false when nothing changes.</summary>
    public bool Update(Guid customerId, ContactDetails details, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);
        if (customerId == CustomerId && HasSameData(details))
        {
            return false;
        }

        CustomerId = customerId;
        Apply(details);
        Touch(now);
        return true;
    }

    /// <summary>Moves the contact to another customer without changing its data (RN-15).</summary>
    public void MoveTo(Guid customerId, DateTimeOffset now)
    {
        CustomerId = customerId;
        Touch(now);
    }

    private bool HasSameData(ContactDetails details) =>
        (Name, Position, Area, Email, PrimaryPhone, SecondaryPhone, WhatsApp, Notes)
        == (details.Name, details.Position, details.Area, details.Email, details.PrimaryPhone, details.SecondaryPhone, details.WhatsApp, details.Notes);

    private void Apply(ContactDetails details)
    {
        Name = details.Name;
        NameKey = details.NameKey;
        Position = details.Position;
        Area = details.Area;
        AreaKey = details.AreaKey;
        Email = details.Email;
        PrimaryPhone = details.PrimaryPhone;
        SecondaryPhone = details.SecondaryPhone;
        WhatsApp = details.WhatsApp;
        Notes = details.Notes;
        SearchText = BuildSearchText(details);
    }

    private static string BuildSearchText(ContactDetails details)
    {
        string?[] texts = [details.Name, details.Position, details.Area, details.Email, details.PrimaryPhone, details.SecondaryPhone, details.WhatsApp, details.Notes];
        string?[] numbers = [details.PrimaryPhone, details.SecondaryPhone, details.WhatsApp];

        return string.Join(
            '\n',
            texts.OfType<string>().Select(TextKeys.Fold)
                .Concat(numbers.OfType<string>().Select(TextKeys.Digits).Where(digits => digits.Length > 0)));
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now;
        Revision++;
    }
}
