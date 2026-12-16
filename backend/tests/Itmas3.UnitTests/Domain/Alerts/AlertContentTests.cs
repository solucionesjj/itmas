using Itmas3.Domain.Alerts;
using Itmas3.Domain.Common;

namespace Itmas3.UnitTests.Domain.Alerts;

/// <summary>SPEC-0012 RN-1: validated content of an alert.</summary>
public sealed class AlertContentTests
{
    [Fact]
    public void CA01_a_valid_alert_is_created()
        => Assert.Equal(
            "Certificado vencido",
            AlertContent.Create("certificate.invalid", AlertSeverity.Critical, " Certificado vencido ", "app.example.com", "/security-scans/targets/1").Title);

    [Theory]
    [InlineData("https://otro.example.com")]
    [InlineData("//otro.example.com")]
    [InlineData("/\\otro.example.com")]
    [InlineData("security-scans")]
    [InlineData("/a b")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/a/%zz")]
    [InlineData("/a/%FF")]
    [InlineData("/a/%C3")]
    [InlineData("/a?x=%zz")]
    [InlineData("/a#%zz")]
    [InlineData("/a/%")]
    [InlineData("/a/%4")]
    public void CA01_a_link_outside_itmas_is_rejected(string link)
        => Assert.Throws<DomainException>(() => AlertContent.Create("t.x", AlertSeverity.Low, "T", "M", link));

    [Fact]
    public void CA01_a_title_of_201_characters_is_rejected()
        => Assert.Throws<DomainException>(() => AlertContent.Create("t.x", AlertSeverity.Low, new string('a', 201), "M", null));

    [Fact]
    public void CA01_an_undefined_severity_is_rejected()
        => Assert.Throws<DomainException>(() => AlertContent.Create("t.x", (AlertSeverity)42, "T", "M", null));

    [Fact]
    public void A_link_with_query_and_fragment_is_accepted()
        => Assert.Equal("/s/runs/1?tab=ports#cert", AlertContent.Create("t.x", AlertSeverity.Low, "T", "M", "/s/runs/1?tab=ports#cert").Link);

    [Fact]
    public void A_properly_encoded_link_is_accepted()
        => Assert.Equal("/a/%C3%A1", AlertContent.Create("t.x", AlertSeverity.Low, "T", "M", "/a/%C3%A1").Link);

    [Fact]
    public void A_title_with_a_line_break_is_rejected_and_a_message_accepts_it()
    {
        Assert.Throws<DomainException>(() => AlertContent.Create("t.x", AlertSeverity.Low, "T\nU", "M", null));
        Assert.Equal("a\n\tb", AlertContent.Create("t.x", AlertSeverity.Low, "T", "a\n\tb", null).Message);
    }

    [Fact]
    public void A_message_with_other_control_characters_is_rejected()
        => Assert.Throws<DomainException>(() => AlertContent.Create("t.x", AlertSeverity.Low, "T", "a\u0007b", null));

    [Fact]
    public void A_message_of_2001_characters_is_rejected()
        => Assert.Throws<DomainException>(() => AlertContent.Create("t.x", AlertSeverity.Low, "T", new string('a', 2001), null));

    [Fact]
    public void A_missing_title_or_message_is_rejected()
    {
        Assert.Throws<DomainException>(() => AlertContent.Create("t.x", AlertSeverity.Low, "  ", "M", null));
        Assert.Throws<DomainException>(() => AlertContent.Create("t.x", AlertSeverity.Low, "T", null, null));
    }

    [Fact]
    public void An_empty_link_is_null()
        => Assert.Null(AlertContent.Create("t.x", AlertSeverity.Low, "T", "M", "  ").Link);

    [Theory]
    [InlineData("Cert")]
    [InlineData("")]
    [InlineData("1x")]
    [InlineData("a.b\n")]
    public void An_invalid_type_is_rejected(string type)
        => Assert.Throws<DomainException>(() => AlertContent.Create(type, AlertSeverity.Low, "T", "M", null));
}
