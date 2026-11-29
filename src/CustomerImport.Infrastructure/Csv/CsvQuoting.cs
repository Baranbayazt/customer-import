namespace CustomerImport.Infrastructure.Csv;

internal static class CsvQuoting
{
    /// <summary>
    /// RFC 4180: a quote opens a quoted field only at the start of a field ("" inside it is an escaped
    /// quote). True when the text ends while such a field is still open. A quote in the middle of a
    /// field is plain bad data and does not open anything.
    /// </summary>
    public static bool EndsInsideQuotes(string text, char delimiter)
    {
        var inQuotes = false;
        var atFieldStart = true;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
            }
            else if (c == '"' && atFieldStart)
            {
                inQuotes = true;
                atFieldStart = false;
            }
            else
            {
                atFieldStart = c == delimiter || c == '\n';
            }
        }

        return inQuotes;
    }
}
