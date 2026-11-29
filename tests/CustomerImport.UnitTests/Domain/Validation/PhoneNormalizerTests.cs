using CustomerImport.Domain.Validation;

namespace CustomerImport.UnitTests.Domain.Validation;

// The seven spellings from contracts/csv-format.md.
public class PhoneNormalizerTests
{
    [Theory]
    [InlineData("05321234567", "+905321234567")]
    [InlineData("5321234567", "+905321234567")]
    [InlineData("+90 532 123 45 67", "+905321234567")]
    [InlineData("90 (532) 123-45-67", "+905321234567")]
    [InlineData("0212 555 12 34", "+902125551234")]
    public void Turkish_numbers_are_normalised_to_e164(string value, string expected)
    {
        PhoneNormalizer.TryNormalize(value, out var normalized).ShouldBeTrue();
        normalized.ShouldBe(expected);
    }

    [Theory]
    [InlineData("532123456")] // 9 digits
    [InlineData("+44 20 7946 0958")] // not Turkish
    [InlineData("+65 9123 4567")] // Singapore: 10 digits once the country code is dropped
    [InlineData("+372 512 3456")] // Estonia
    [InlineData("(+65) 9123 4567")] // country code after a bracket
    [InlineData("tel:+65 9123 4567")]
    [InlineData("441234567890")] // 12 digits that do not start with 90
    [InlineData("53212345678")] // 11 digits without the leading 0
    [InlineData("5551234")]
    [InlineData("0000000000")] // area code cannot start with 0
    [InlineData("abc")]
    public void Other_values_are_rejected(string value)
    {
        PhoneNormalizer.TryNormalize(value, out _).ShouldBeFalse();
    }
}
