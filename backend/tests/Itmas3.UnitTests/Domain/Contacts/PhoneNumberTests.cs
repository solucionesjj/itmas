using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;

namespace Itmas3.UnitTests.Domain.Contacts;

/// <summary>SPEC-0013 RN-6: phone numbers and the number to dial.</summary>
public sealed class PhoneNumberTests
{
    private const string Field = "El teléfono principal";

    [Theory]
    [InlineData("300 000 0001", "3000000001")]
    [InlineData("+57 (300) 000-0001 ext. 12", "+573000000001")]
    [InlineData("(+57) 300 000 0001", "+573000000001")]
    [InlineData("601.000.0001 x12", "6010000001")]
    [InlineData("601 000 0001 EXT 12", "6010000001")]
    [InlineData("123", "123")]
    [InlineData("+123456789012345", "+123456789012345")]
    public void CA05_dial_keeps_the_plus_and_the_digits_without_the_extension(string number, string dial) =>
        Assert.Equal(dial, PhoneNumber.Dial(PhoneNumber.Normalize(number, Field)!));

    [Fact]
    public void CA05_the_number_is_kept_as_written() =>
        Assert.Equal("+57 (300) 000-0001 ext. 12", PhoneNumber.Normalize(" +57 (300) 000-0001 ext. 12 ", Field));

    [Fact]
    public void Invisible_marks_and_hard_spaces_are_removed() =>
        Assert.Equal("+57 300 000 0001", PhoneNumber.Normalize("‪+57 300 000 0001‬", Field));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ​ ")]
    public void An_empty_phone_is_absent(string? value) => Assert.Null(PhoneNumber.Normalize(value, Field));

    [Theory]
    [InlineData("12")]
    [InlineData("1234567890123456")]
    [InlineData("300+0000001")]
    [InlineData("++57300")]
    [InlineData("300 000 0001 / 300 000 0002")]
    [InlineData("no tiene")]
    [InlineData("300 000 0001 ext. 1234567")]
    [InlineData("300 000 0001 ext.")]
    [InlineData("ext. 123")]
    [InlineData("tel:300")]
    [InlineData("٣٠٠٠٠٠٠")]
    public void An_invalid_phone_is_rejected(string value)
    {
        var error = Assert.Throws<DomainException>(() => PhoneNumber.Normalize(value, Field));

        Assert.StartsWith("El teléfono principal no es válido.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_phone_admits_40_characters_and_not_41()
    {
        var longest = "300" + new string('-', 37);

        Assert.Equal(40, PhoneNumber.Normalize(longest, Field)!.Length);
        Assert.Throws<DomainException>(() => PhoneNumber.Normalize(longest + "-", Field));
    }

    [Fact]
    public void Same_number_with_other_separators() => Assert.True(PhoneNumber.AreSame("300-000-0001", "300 000 0001"));

    [Fact]
    public void Other_extension_is_not_the_same() => Assert.False(PhoneNumber.AreSame("300 000 0001 ext. 1", "300 000 0001 ext. 2"));

    [Fact]
    public void Other_number_is_not_the_same() => Assert.False(PhoneNumber.AreSame("300 000 0001", "300 000 0002"));
}
