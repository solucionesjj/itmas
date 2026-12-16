using Itmas3.Domain.Contacts;

namespace Itmas3.UnitTests.Domain.Contacts;

/// <summary>SPEC-0013 RF-3, RN-3 to RN-5 and RN-7: comparison keys without accents.</summary>
public sealed class TextKeysTests
{
    [Theory]
    [InlineData("ACME S.A.S.", "Acme SAS")]
    [InlineData("Compañía Ñandú, S.A.", "compania nandu SA")]
    public void CA08_customers_that_only_differ_in_case_accents_spaces_dots_or_commas_share_the_key(string a, string b) =>
        Assert.Equal(TextKeys.Customer(a), TextKeys.Customer(b));

    [Fact]
    public void CA08_a_different_name_has_another_key() =>
        Assert.NotEqual(TextKeys.Customer("Acme"), TextKeys.Customer("ACME S.A.S."));

    [Fact]
    public void CA09_composed_and_decomposed_accents_are_the_same() =>
        Assert.Equal(TextKeys.Compact("ana ruíz"), TextKeys.Compact("Ana  Ruíz"));

    [Theory]
    [InlineData("ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖØÙÚÛÜÝÞß", "aaaaaaaceeeeiiiidnoooooouuuuyts")]
    [InlineData("àáâãäåæçèéêëìíîïðñòóôõöøùúûüýþÿ", "aaaaaaaceeeeiiiidnoooooouuuuyty")]
    [InlineData("ĀąĆčĎđĒěĜģĤħĨıĲĳĴĵĶĸĹłŃŉŊŋŌőŒœŔřŚšŢŧŨųŴŵŶŸŹžſ", "aaccddeegghhiiiijjkkllnnnnoooorrssttuuwwyyzzs")]
    public void Fold_replaces_every_accented_latin_letter(string value, string expected) =>
        Assert.Equal(expected, TextKeys.Fold(value));

    [Fact]
    public void Fold_keeps_spaces_punctuation_and_other_scripts() =>
        Assert.Equal("ana r. (ti) × 東京", TextKeys.Fold("Ana R. (TI) × 東京"));

    [Fact]
    public void Fold_never_lengthens_the_text() =>
        Assert.All("ßæœþĳŉĿſŁđÿİ", c => Assert.Equal(1, TextKeys.Fold(c.ToString()).Length));

    [Fact]
    public void Keys_ignore_the_invisible_marks_of_pasted_text()
    {
        Assert.Equal("+57300", TextKeys.Fold("\u202A+57300\u202C"));
        Assert.Equal("cliente", TextKeys.Compact("\uFEFFCliente\u200B"));
    }

    [Fact]
    public void Keys_drop_what_the_database_rejects_and_keep_the_emoji()
    {
        Assert.Equal("ana", TextKeys.Compact("A\0n\uD800a\uDC00\u0007"));
        Assert.Equal("a b", TextKeys.Fold("a\tb").Replace('\t', ' '));
        Assert.Equal("eva😀", TextKeys.Compact("Eva 😀"));
    }

    [Fact]
    public void Digits_only_keeps_the_ascii_digits() => Assert.Equal("573000000001", TextKeys.Digits("+57 (300) 000-0001 ٣"));
}
