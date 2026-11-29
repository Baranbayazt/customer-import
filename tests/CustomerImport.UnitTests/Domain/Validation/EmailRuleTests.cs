using CustomerImport.Domain.Validation;

namespace CustomerImport.UnitTests.Domain.Validation;

public class EmailRuleTests
{
    [Theory]
    [InlineData("ayse.yilmaz@ornek.com", "ayse.yilmaz@ornek.com")]
    [InlineData("Mehmet.Oz@Ornek.COM.TR", "mehmet.oz@ornek.com.tr")]
    [InlineData("a+tag@sub.ornek.io", "a+tag@sub.ornek.io")]
    public void Valid_addresses_are_accepted_and_lower_cased(string value, string expected)
    {
        EmailRule.TryNormalize(value, out var normalized).ShouldBeTrue();
        normalized.ShouldBe(expected);
    }

    [Fact]
    public void Length_limit_counts_characters_not_utf16_units()
    {
        var local = string.Concat(Enumerable.Repeat("😀", 124));

        EmailRule.TryNormalize(local + "@ab.com", out _).ShouldBeTrue();
        EmailRule.TryNormalize(local + string.Concat(Enumerable.Repeat("😀", 124)) + "@ab.com", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("a\u0007b@ornek.com")]
    [InlineData("ab\u200B@ornek.com")]
    public void Control_and_invisible_characters_make_an_address_invalid(string value)
    {
        EmailRule.TryNormalize(value, out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("zeynep@@ornek")]
    [InlineData("no-at-sign.com")]
    [InlineData("@ornek.com")]
    [InlineData("ayse@")]
    [InlineData("ayse@ornek")]
    [InlineData("ayse @ornek.com")]
    [InlineData("ayse@ornek.")]
    [InlineData("ayse@.com")]
    [InlineData("a@b..com")]
    public void Structurally_invalid_addresses_are_rejected(string value)
    {
        EmailRule.TryNormalize(value, out _).ShouldBeFalse();
    }

    [Fact]
    public void Length_limit_is_254_characters()
    {
        var local = new string('a', 64);
        var domain = new string('b', 254 - local.Length - 1 - 4) + ".com";
        var atLimit = $"{local}@{domain}";

        atLimit.Length.ShouldBe(254);
        EmailRule.TryNormalize(atLimit, out _).ShouldBeTrue();
        EmailRule.TryNormalize("c" + atLimit, out _).ShouldBeFalse();
    }
}
