using System.Globalization;
using CustomerImport.Domain.Common;

namespace CustomerImport.Domain.Validation;

/// <summary>
/// Exact, culture-independent parsing of the formats in contracts/csv-format.md. MM/dd/yyyy is not
/// accepted on purpose: 03/04/2024 cannot be told apart from dd/MM/yyyy.
/// </summary>
public static class DateFieldParser
{
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd.MM.yyyy", "dd/MM/yyyy"];

    private static readonly string[] LocalDateTimeFormats =
        [.. DateFormats, "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss", "dd.MM.yyyy HH:mm:ss"];

    private static readonly string[] OffsetDateTimeFormats = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:sszzz"];

    public static bool TryParseBirthDate(string value, out DateOnly date) =>
        DateOnly.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>Values without an offset are Istanbul local time; the result is always UTC.</summary>
    public static bool TryParseCreatedDate(string value, out DateTimeOffset utc)
    {
        if (DateTimeOffset.TryParseExact(value, OffsetDateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var withOffset))
        {
            utc = withOffset.ToUniversalTime();
            return true;
        }

        if (DateTime.TryParseExact(value, LocalDateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            && !TurkeyTime.Zone.IsInvalidTime(local))
        {
            utc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, TurkeyTime.Zone), TimeSpan.Zero);
            return true;
        }

        utc = default;
        return false;
    }
}
