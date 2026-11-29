using System.Globalization;
using CustomerImport.Domain.Validation;

namespace CustomerImport.UnitTests.Domain.Validation;

public class DateFieldParserTests
{
    [Theory]
    [InlineData("1990-04-12")]
    [InlineData("12.04.1990")]
    [InlineData("12/04/1990")]
    public void Birth_date_accepts_the_three_documented_formats(string value)
    {
        DateFieldParser.TryParseBirthDate(value, out var date).ShouldBeTrue();
        date.ShouldBe(new DateOnly(1990, 4, 12));
    }

    [Theory]
    [InlineData("04/12/1990 extra")]
    [InlineData("1990-13-01")]
    [InlineData("31.02.1990")]
    [InlineData("1990/04/12")]
    [InlineData("12-04-1990")]
    [InlineData("")]
    public void Birth_date_rejects_other_values(string value)
    {
        DateFieldParser.TryParseBirthDate(value, out _).ShouldBeFalse();
    }

    [Fact]
    public void Us_month_first_format_is_not_guessed()
    {
        // 13/04/1990 is unambiguous day-first; 04/13/1990 would be US style and must be rejected.
        DateFieldParser.TryParseBirthDate("04/13/1990", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("2024-01-15", "2024-01-14T21:00:00Z")]
    [InlineData("15.01.2024", "2024-01-14T21:00:00Z")]
    [InlineData("2024-01-15 09:30:00", "2024-01-15T06:30:00Z")]
    [InlineData("2024-01-15T09:30:00", "2024-01-15T06:30:00Z")]
    [InlineData("15.01.2024 09:30:00", "2024-01-15T06:30:00Z")]
    [InlineData("2024-01-15T09:30:00Z", "2024-01-15T09:30:00Z")]
    [InlineData("2024-01-15T09:30:00+01:00", "2024-01-15T08:30:00Z")]
    public void Created_date_without_offset_is_istanbul_time_stored_as_utc(string value, string expectedUtc)
    {
        DateFieldParser.TryParseCreatedDate(value, out var parsed).ShouldBeTrue();
        parsed.ShouldBe(DateTimeOffset.Parse(expectedUtc, CultureInfo.InvariantCulture));
        parsed.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Istanbul_offset_follows_history_before_2016()
    {
        // Turkey observed DST (+03:00 in summer, +02:00 in winter) until 2016.
        DateFieldParser.TryParseCreatedDate("2010-01-15 12:00:00", out var winter).ShouldBeTrue();
        winter.ShouldBe(new DateTimeOffset(2010, 1, 15, 10, 0, 0, TimeSpan.Zero));
    }

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    public void Result_does_not_depend_on_the_server_culture(string culture)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            DateFieldParser.TryParseBirthDate("01.02.2024", out var date).ShouldBeTrue();
            date.ShouldBe(new DateOnly(2024, 2, 1));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Created_date_rejects_garbage()
    {
        DateFieldParser.TryParseCreatedDate("yesterday", out _).ShouldBeFalse();
    }
}
