namespace CustomerImport.Infrastructure.Csv;

/// <summary>
/// CSV formula injection guard (OWASP): a cell starting with = + - @ tab or CR is prefixed with an
/// apostrophe so spreadsheet applications show it as text instead of evaluating it.
/// </summary>
public static class SpreadsheetSafe
{
    public static string Escape(string value) =>
        value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
}
