using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;

namespace Itmas3.UnitTests.Domain.Contacts;

/// <summary>SPEC-0013 RN-2 and RN-3: customers.</summary>
public sealed class CustomerTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Created.AddHours(1);

    [Fact]
    public void A_customer_is_created_with_a_clean_name_and_its_key()
    {
        var customer = Customer.Create("  ACME   S.A.S. ", Created);

        Assert.Equal("ACME S.A.S.", customer.Name);
        Assert.Equal("acmesas", customer.NameKey);
        Assert.Equal(1, customer.Revision);
        Assert.Equal(Created, customer.CreatedAt);
        Assert.Equal(Created, customer.UpdatedAt);
    }

    [Theory]
    [InlineData(null, "El nombre del cliente es obligatorio.")]
    [InlineData("  ​ ", "El nombre del cliente es obligatorio.")]
    [InlineData("...", "El nombre del cliente debe tener al menos una letra o un número.")]
    [InlineData("Ac\u0007me", "El nombre del cliente contiene caracteres no permitidos.")]
    public void CA07_the_name_is_required_and_needs_a_letter_or_a_digit(string? name, string message) =>
        Assert.Equal(message, Assert.Throws<DomainException>(() => Customer.Create(name, Created)).Message);

    [Fact]
    public void The_name_admits_150_characters_and_not_151()
    {
        Assert.Equal(150, Customer.Create(new string('a', 150), Created).Name.Length);
        Assert.Throws<DomainException>(() => Customer.Create(new string('a', 151), Created));
    }

    [Fact]
    public void CA27_rename_to_another_spelling_changes_the_name_and_the_revision()
    {
        var customer = Customer.Create("Acme", Created);

        Assert.True(customer.Rename("ACME", Later));

        Assert.Equal("ACME", customer.Name);
        Assert.Equal("acme", customer.NameKey);
        Assert.Equal(2, customer.Revision);
        Assert.Equal(Later, customer.UpdatedAt);
    }

    [Fact]
    public void Rename_to_another_name_changes_the_key()
    {
        var customer = Customer.Create("Acme", Created);

        customer.Rename("Otra", Later);

        Assert.Equal("otra", customer.NameKey);
    }

    [Fact]
    public void Rename_with_the_same_spelling_changes_nothing()
    {
        var customer = Customer.Create("Acme", Created);

        Assert.False(customer.Rename(" Acme ", Later));

        Assert.Equal(1, customer.Revision);
        Assert.Equal(Created, customer.UpdatedAt);
    }
}
