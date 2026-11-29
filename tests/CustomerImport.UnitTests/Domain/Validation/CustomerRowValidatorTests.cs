using CustomerImport.Domain.Validation;
using Microsoft.Extensions.Time.Testing;

namespace CustomerImport.UnitTests.Domain.Validation;

public class CustomerRowValidatorTests
{
    private static readonly FakeTimeProvider Clock = new(new DateTimeOffset(2026, 11, 29, 9, 0, 0, TimeSpan.Zero));
    private readonly CustomerRowValidator _sut = new(Clock);

    private static CustomerFields Valid() => new(
        "C-000001", "Ayşe", "Yılmaz", "10000000146", "ayse.yilmaz@ornek.com", "05321234567", "1990-04-12", "2024-01-15");

    [Fact]
    public void Valid_row_is_normalised()
    {
        var result = _sut.Validate(Valid() with { Email = " Ayse.Yilmaz@Ornek.com ", FirstName = "  Ayşe " });

        result.IsValid.ShouldBeTrue();
        result.ErrorCodes.ShouldBeEmpty();
        var customer = result.Customer!;
        customer.CustomerId.ShouldBe("C-000001");
        customer.FirstName.ShouldBe("Ayşe");
        customer.NationalId.ShouldBe("10000000146");
        customer.Email.ShouldBe("ayse.yilmaz@ornek.com");
        customer.Phone.ShouldBe("+905321234567");
        customer.BirthDate.ShouldBe(new DateOnly(1990, 4, 12));
        customer.CreatedDate.ShouldBe(new DateTimeOffset(2024, 1, 14, 21, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Every_blank_field_is_reported_as_required()
    {
        var result = _sut.Validate(new CustomerFields(" ", "", "\t", "", "", " ", "", ""));

        result.IsValid.ShouldBeFalse();
        result.Customer.ShouldBeNull();
        result.ErrorCodes.ShouldBe(
        [
            ImportErrorCodes.RequiredCustomerId, ImportErrorCodes.RequiredFirstName, ImportErrorCodes.RequiredLastName,
            ImportErrorCodes.RequiredNationalId, ImportErrorCodes.RequiredEmail, ImportErrorCodes.RequiredPhone,
            ImportErrorCodes.RequiredBirthDate, ImportErrorCodes.RequiredCreatedDate,
        ]);
    }

    [Fact]
    public void All_violations_of_the_contract_example_row_are_collected()
    {
        // Row 4 of the example in contracts/csv-format.md.
        var row = new CustomerFields("C-000003", "Zeynep", "Kaya", "10000000147", "zeynep@@ornek", "5551234", "2030-01-01", "2024-01-16");

        var result = _sut.Validate(row);

        result.ErrorCodes.ShouldBe(
        [
            ImportErrorCodes.InvalidNationalIdChecksum, ImportErrorCodes.InvalidEmail, ImportErrorCodes.InvalidPhone,
            ImportErrorCodes.BirthDateOutOfRange, ImportErrorCodes.CreatedDateBeforeBirthDate,
        ]);
    }

    [Fact]
    public void Length_limits_apply_after_trimming()
    {
        var result = _sut.Validate(Valid() with
        {
            CustomerId = new string('x', 51),
            FirstName = new string('a', 101),
            LastName = "  " + new string('b', 100) + "  ",
        });

        result.ErrorCodes.ShouldBe([ImportErrorCodes.CustomerIdTooLong, ImportErrorCodes.FirstNameTooLong]);
    }

    [Fact]
    public void Length_counts_characters_not_utf16_units()
    {
        var emoji = string.Concat(Enumerable.Repeat("😀", 100));

        _sut.Validate(Valid() with { FirstName = emoji }).ErrorCodes.ShouldBeEmpty();
        _sut.Validate(Valid() with { FirstName = emoji + "😀" }).ErrorCodes.ShouldBe([ImportErrorCodes.FirstNameTooLong]);
    }

    [Theory]
    [InlineData("1899-12-31", ImportErrorCodes.BirthDateOutOfRange)]
    [InlineData("2026-11-30", ImportErrorCodes.BirthDateOutOfRange)]
    [InlineData("not-a-date", ImportErrorCodes.InvalidBirthDate)]
    public void Birth_date_must_be_a_real_date_between_1900_and_today(string birthDate, string expected)
    {
        _sut.Validate(Valid() with { BirthDate = birthDate }).ErrorCodes[0].ShouldBe(expected);
    }

    [Fact]
    public void Future_birth_date_also_breaks_the_created_after_birth_rule()
    {
        _sut.Validate(Valid() with { BirthDate = "2026-11-30" }).ErrorCodes
            .ShouldBe([ImportErrorCodes.BirthDateOutOfRange, ImportErrorCodes.CreatedDateBeforeBirthDate]);
    }

    [Fact]
    public void Birth_date_today_and_1900_01_01_are_allowed()
    {
        _sut.Validate(Valid() with { BirthDate = "1900-01-01" }).IsValid.ShouldBeTrue();
        _sut.Validate(Valid() with { BirthDate = "2026-11-29", CreatedDate = "2026-11-29" }).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Created_date_in_the_future_is_rejected()
    {
        _sut.Validate(Valid() with { CreatedDate = "2026-11-29T09:00:01Z" }).ErrorCodes
            .ShouldBe([ImportErrorCodes.CreatedDateInFuture]);
    }

    [Fact]
    public void Unparseable_created_date_does_not_trigger_the_cross_field_rule()
    {
        _sut.Validate(Valid() with { CreatedDate = "??" }).ErrorCodes.ShouldBe([ImportErrorCodes.InvalidCreatedDate]);
    }

    [Theory]
    [InlineData("01234567890", ImportErrorCodes.InvalidNationalIdFormat)]
    [InlineData("10000000147", ImportErrorCodes.InvalidNationalIdChecksum)]
    public void National_id_errors_distinguish_format_from_checksum(string nationalId, string expected)
    {
        _sut.Validate(Valid() with { NationalId = nationalId }).ErrorCodes.ShouldBe([expected]);
    }

    [Theory]
    [InlineData("\u200B")]
    [InlineData("\u200B\u200D ")]
    public void Name_of_invisible_characters_only_is_missing(string name)
    {
        _sut.Validate(Valid() with { FirstName = name }).ErrorCodes.ShouldBe([ImportErrorCodes.RequiredFirstName]);
    }

    [Fact]
    public void National_id_with_surrounding_spaces_is_valid_and_stored_trimmed()
    {
        var result = _sut.Validate(Valid() with { NationalId = "  " + Valid().NationalId + " " });

        result.ErrorCodes.ShouldBeEmpty();
        result.Customer!.NationalId.ShouldBe(Valid().NationalId);
    }
}
