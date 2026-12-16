using Itmas3.Domain.Alerts;
using Itmas3.Domain.Common;

namespace Itmas3.UnitTests.Domain.Alerts;

/// <summary>SPEC-0012 RN-1 and RN-5: keys and re-notify interval.</summary>
public sealed class AlertRulesTests
{
    [Fact]
    public void CA14_an_interval_under_one_hour_is_rejected()
    {
        Assert.Throws<DomainException>(() => AlertRules.RenotifyInterval(TimeSpan.FromMinutes(59)));
        Assert.Equal(TimeSpan.FromHours(1), AlertRules.RenotifyInterval(TimeSpan.FromHours(1)));
        Assert.Null(AlertRules.RenotifyInterval(null));
    }

    [Fact]
    public void A_dedup_key_of_301_characters_is_rejected()
    {
        Assert.Throws<DomainException>(() => AlertRules.DedupKey(new string('a', 301)));
        Assert.Equal(300, AlertRules.DedupKey(new string('a', 300)).Length);
    }

    [Fact]
    public void A_dedup_key_is_trimmed_and_required()
    {
        Assert.Equal("k", AlertRules.DedupKey(" k "));
        Assert.Throws<DomainException>(() => AlertRules.DedupKey("  "));
        Assert.Throws<DomainException>(() => AlertRules.DedupKey(null));
        Assert.Throws<DomainException>(() => AlertRules.DedupKey("a\nb"));
    }

    [Theory]
    [InlineData("Security")]
    [InlineData("x")]
    [InlineData("a_b")]
    [InlineData("security-scans\n")]
    public void An_invalid_source_key_is_a_programming_error(string key)
        => Assert.Throws<ArgumentException>(() => AlertRules.SourceKey(key));

    [Fact]
    public void A_valid_source_key_is_returned()
        => Assert.Equal("security-scans", AlertRules.SourceKey("security-scans"));
}
