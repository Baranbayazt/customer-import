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

    // Excel in Turkish locale saves CSV with ';', so the delimiter is the candidate seen most often outside quotes.
    private static char DetectDelimiter(string line)
    {
        var counts = new int[Candidates.Length];
        var quoted = false;
        foreach (var c in line)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }
            else if (!quoted)
            {
                var index = Array.IndexOf(Candidates, c);
                if (index >= 0)
                {
                    counts[index]++;
                }
            }
        }

        var best = Array.IndexOf(counts, counts.Max());
        return counts[best] == 0 ? ',' : Candidates[best];
    }
}
