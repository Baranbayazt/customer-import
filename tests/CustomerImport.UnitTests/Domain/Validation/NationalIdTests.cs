using CustomerImport.Domain.Validation;

namespace CustomerImport.UnitTests.Domain.Validation;

// Vectors from contracts/csv-format.md, each checked independently before being pinned here.
public class NationalIdTests
{
    [Theory]
    [InlineData("10000000146")]
    [InlineData("12345678950")]
    [InlineData("19090909018")] // intermediate value is -29: catches C#'s negative remainder
    [InlineData("99999999990")] // foreign residents' range uses the same algorithm
    public void Valid_numbers_pass(string value)
    {
        NationalId.Validate(value).ShouldBeNull();
    }

    [Theory]
    [InlineData("10000000147")] // 11th digit wrong
    [InlineData("10000000156")] // 10th digit wrong
    public void Wrong_check_digits_are_a_checksum_error(string value)
    {
        NationalId.Validate(value).ShouldBe(ImportErrorCodes.InvalidNationalIdChecksum);
    }

    [Theory]
    [InlineData("01234567890")] // leading zero
    [InlineData("1234567890")] // 10 digits
    [InlineData("123456789012")] // 12 digits
    [InlineData("1234567890A")] // not a digit
    [InlineData("１２３４５６７８９０１")] // full-width digits are not ASCII digits
    public void Malformed_numbers_are_a_format_error(string value)
    {
        NationalId.Validate(value).ShouldBe(ImportErrorCodes.InvalidNationalIdFormat);
    }

    [Fact]
    public void Check_digits_are_computed_with_a_non_negative_modulo()
    {
        NationalId.ComputeCheckDigits([1, 9, 0, 9, 0, 9, 0, 9, 0]).ShouldBe((1, 8));
        NationalId.ComputeCheckDigits([1, 0, 0, 0, 0, 0, 0, 0, 1]).ShouldBe((4, 6));
    }
}
