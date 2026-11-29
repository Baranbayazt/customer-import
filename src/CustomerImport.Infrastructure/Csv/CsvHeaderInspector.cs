using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using CustomerImport.Application.Abstractions;

namespace CustomerImport.Infrastructure.Csv;

/// <summary>Reads only the first line: detects the delimiter and lists missing required columns.</summary>
public sealed class CsvHeaderInspector : ICsvHeaderInspector
{
    private static readonly char[] Candidates = [',', ';', '\t'];

    public async Task<HeaderInspection> InspectAsync(Stream content, CancellationToken cancellationToken)
    {
        using var text = new StreamReader(content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var line = await text.ReadLineAsync(cancellationToken) ?? string.Empty;
        var delimiter = DetectDelimiter(line);

        // BadDataFound = null: a stray quote stays in the column name and shows up as a missing column.
        // The default handler throws, and its message carries the whole line, which may be a data row.
        var config = new CsvConfiguration(CultureInfo.InvariantCulture) { Delimiter = delimiter.ToString(), Mode = CsvMode.RFC4180, BadDataFound = null };
        using var parser = new CsvParser(new StringReader(line), config);
        var header = parser.Read() ? parser.Record ?? [] : [];

        return new HeaderInspection(delimiter, CsvHeader.MissingColumns(header), CsvQuoting.EndsInsideQuotes(line, delimiter));
    }

    // Excel in Turkish locale saves CSV with ';', so the delimiter is the candidate seen most often
    // outside quotes. A quote opens a field only at its start, which depends on the delimiter, so each
    // candidate is counted under its own rules: "Not"lar" in an extra column is data, not a quote.
    private static char DetectDelimiter(string line)
    {
        var best = ',';
        var bestCount = 0;
        foreach (var candidate in Candidates)
        {
            var count = CountOutsideQuotes(line, candidate);
            if (count > bestCount)
            {
                (best, bestCount) = (candidate, count);
            }
        }

        return best;
    }

    private static int CountOutsideQuotes(string line, char delimiter)
    {
        var count = 0;
        var inQuotes = false;
        var atFieldStart = true;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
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
                atFieldStart = c == delimiter;
                count += atFieldStart ? 1 : 0;
            }
        }

        return count;
    }
}
