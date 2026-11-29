namespace CustomerImport.Domain.Validation;

/// <summary>
/// Turkish numbers only: punctuation is dropped, a leading 0 / 90 / +90 is stripped, and the
/// remaining 10 digits (not starting with 0) are stored as +90XXXXXXXXXX.
/// </summary>
public static class PhoneNormalizer
{
    public static bool TryNormalize(string value, out string normalized)
    {
        normalized = string.Empty;

        // A country code other than +90 is a foreign number, even if its digits happen to count to 10.
        // The '+' may follow a bracket or a label ("(+65) …", "tel:+65 …").
        var plus = value.IndexOf('+');
        if (plus >= 0 && !new string(value[plus..].Where(char.IsAsciiDigit).ToArray()).StartsWith("90", StringComparison.Ordinal))
        {
            return false;
        }

        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());

        var national = digits switch
        {
            { Length: 12 } when digits.StartsWith("90", StringComparison.Ordinal) => digits[2..],
            { Length: 11 } when digits[0] == '0' => digits[1..],
            _ => digits,
        };

        if (national.Length != 10 || national[0] == '0')
        {
            return false;
        }

        normalized = "+90" + national;
        return true;
    }
}
