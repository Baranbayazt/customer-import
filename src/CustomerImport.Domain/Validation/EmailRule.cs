using System.Globalization;

namespace CustomerImport.Domain.Validation;

/// <summary>
/// Structural check only (one @, both sides present, dotted domain, no whitespace, ≤ 254 chars).
/// A full RFC 5322 regex is hard to maintain and prone to catastrophic backtracking.
/// </summary>
public static class EmailRule
{
    public const int MaxLength = 254;

    public static bool TryNormalize(string value, out string normalized)
    {
        normalized = value.ToLowerInvariant();
        var at = value.IndexOf('@', StringComparison.Ordinal);

        if (value.EnumerateRunes().Count() > MaxLength || at <= 0 || at != value.LastIndexOf('@') || value.Any(IsHidden))
        {
            return false;
        }

        var domain = value.AsSpan(at + 1);
        return domain.Length >= 3
            && domain.Contains('.')
            && domain[0] != '.'
            && domain[^1] != '.'
            && !domain.Contains("..", StringComparison.Ordinal);
    }

    // Whitespace, control characters and invisible format characters (zero-width space, BOM): an
    // address containing one looks valid on screen but cannot be delivered to.
    private static bool IsHidden(char c) =>
        char.IsWhiteSpace(c) || char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format;
}
