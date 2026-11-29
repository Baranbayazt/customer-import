namespace CustomerImport.Domain.Validation;

/// <summary>T.C. kimlik numarası: 11 digits, first digit not 0, two check digits.</summary>
public static class NationalId
{
    public const int Length = 11;

    /// <returns>Null when valid, otherwise the error code.</returns>
    public static string? Validate(string value)
    {
        if (value.Length != Length || value[0] == '0' || !value.All(char.IsAsciiDigit))
        {
            return ImportErrorCodes.InvalidNationalIdFormat;
        }

        Span<int> digits = stackalloc int[Length];
        for (var i = 0; i < Length; i++)
        {
            digits[i] = value[i] - '0';
        }

        var (tenth, eleventh) = ComputeCheckDigits(digits[..9]);
        return digits[9] == tenth && digits[10] == eleventh ? null : ImportErrorCodes.InvalidNationalIdChecksum;
    }

    public static (int Tenth, int Eleventh) ComputeCheckDigits(ReadOnlySpan<int> firstNine)
    {
        var odd = firstNine[0] + firstNine[2] + firstNine[4] + firstNine[6] + firstNine[8];
        var even = firstNine[1] + firstNine[3] + firstNine[5] + firstNine[7];

        // C#'s % keeps the sign of the dividend (-29 % 10 == -9); the algorithm needs 0..9.
        var tenth = (((odd * 7) - even) % 10 + 10) % 10;
        var eleventh = (odd + even + tenth) % 10;
        return (tenth, eleventh);
    }
}
