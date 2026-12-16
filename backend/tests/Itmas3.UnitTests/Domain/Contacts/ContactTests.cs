using Itmas3.Domain.Contacts;

namespace Itmas3.UnitTests.Domain.Contacts;

/// <summary>SPEC-0013 §13 and RN-15: the contact, its search text and its changes.</summary>
public sealed class ContactTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Created.AddHours(1);
    private static readonly Guid CustomerId = Guid.CreateVersion7();

    private static readonly ContactDraft Draft = new(
        "Ana Ruíz", "Jefe de TI", "Operación", "ana@a.example", "300 000 0001", "+57 (601) 000-0002 ext. 3", "300-000-0009", "Turno de día");

    [Fact]
    public void CA01_search_text_has_no_accents()
    {
        var contact = NewContact();

        Assert.StartsWith("ana ruiz\njefe de ti\noperacion\nana@a.example\n", contact.SearchText, StringComparison.Ordinal);
        Assert.Contains("\nturno de dia", contact.SearchText, StringComparison.Ordinal);
    }

    [Fact]
    public void CA02_search_text_has_the_phone_digits()
    {
        var text = NewContact().SearchText;

        Assert.Contains("\n3000000001", text, StringComparison.Ordinal);
        Assert.Contains("\n5760100000023", text, StringComparison.Ordinal);
        Assert.Contains("\n3000000009", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Update_recalculates_the_keys_and_the_search_text()
    {
        var contact = NewContact();
        var other = Guid.CreateVersion7();

        Assert.True(contact.Update(other, ContactDetails.Create(Draft with { Name = "Eva Díaz", Area = "Compras" }), Later));

        Assert.Equal(other, contact.CustomerId);
        Assert.Equal("evadiaz", contact.NameKey);
        Assert.Equal("compras", contact.AreaKey);
        Assert.StartsWith("eva diaz\n", contact.SearchText, StringComparison.Ordinal);
        Assert.DoesNotContain("ana ruiz", contact.SearchText, StringComparison.Ordinal);
        Assert.Equal(2, contact.Revision);
        Assert.Equal(Later, contact.UpdatedAt);
        Assert.Equal(Created, contact.CreatedAt);
    }

    [Fact]
    public void Update_without_changes_returns_false_and_keeps_the_revision()
    {
        var contact = NewContact();

        Assert.False(contact.Update(CustomerId, ContactDetails.Create(Draft), Later));

        Assert.Equal(1, contact.Revision);
        Assert.Equal(Created, contact.UpdatedAt);
    }

    [Fact]
    public void CA10_update_with_another_spelling_of_the_area_is_a_change()
    {
        var contact = NewContact();

        Assert.True(contact.Update(CustomerId, ContactDetails.Create(Draft with { Area = "Operacion" }), Later));

        Assert.Equal("Operacion", contact.Area);
    }

    [Fact]
    public void MoveTo_changes_only_the_customer_and_the_revision()
    {
        var contact = NewContact();
        var untouched = NewContact();
        var target = Guid.CreateVersion7();

        contact.MoveTo(target, Later);

        Assert.Equal(target, contact.CustomerId);
        Assert.Equal(2, contact.Revision);
        Assert.Equal(Later, contact.UpdatedAt);
        Assert.Equal(
            (untouched.Name, untouched.Position, untouched.Area, untouched.Email, untouched.PrimaryPhone, untouched.SecondaryPhone, untouched.WhatsApp, untouched.Notes, untouched.SearchText),
            (contact.Name, contact.Position, contact.Area, contact.Email, contact.PrimaryPhone, contact.SecondaryPhone, contact.WhatsApp, contact.Notes, contact.SearchText));
    }

    private static Contact NewContact() => Contact.Create(CustomerId, ContactDetails.Create(Draft), Created);
}
