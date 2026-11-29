using System.Text.RegularExpressions;

namespace CustomerImport.Infrastructure.Csv;

/// <summary>
/// CSV formula injection guard (OWASP): a cell starting with = + - @, tab, CR, LF or a full-width
/// ＝ ＋ － ＠ (read as formulas in some locales) is prefixed with an apostrophe so spreadsheet
/// applications show it as text instead of evaluating it.
/// </summary>
public static partial class SpreadsheetSafe
{
    public static string Escape(string value) =>
        value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n' or '＝' or '＋' or '－' or '＠'
            ? "'" + value
            : value;

    /// <summary>
    /// For a raw CSV line kept inside one cell: a spreadsheet opened with ';' or tab as list separator
    /// (Turkish Excel uses ';') splits it again, and a line break inside a quoted field starts a new row
    /// there, so every text that starts after a separator or a line break is escaped.
    /// </summary>
    public static string EscapeEmbedded(string rawLine) => FieldStart().Replace(rawLine, "$1$2'");

    // A quoted field ("=…") is unwrapped by the spreadsheet, so the apostrophe goes after the quotes.
    [GeneratedRegex(@"(^|[,;\t\n]|\r(?!\n))(""*)(?=[=+\-@\r\n＝＋－＠])")]
    private static partial Regex FieldStart();
}
