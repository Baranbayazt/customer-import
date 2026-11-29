using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Uploads;
using CustomerImport.Domain.Validation;
using CsvRow = CustomerImport.Application.Abstractions.CsvRow;

namespace CustomerImport.Infrastructure.Csv;

/// <summary>
/// Streams records with CsvHelper's parser (RFC 4180: quotes, escaped quotes, line breaks inside
/// quotes). A broken row becomes a CsvRow without fields instead of an exception, so one bad line
/// never stops a million-row file.
/// </summary>
public sealed class CsvRowReader : ICsvRowReader
{
    /// <summary>
    /// Same bound as an upload line (64 KB): a field this long can only be an unclosed quote running
    /// across lines, and the bound keeps memory flat when that happens.
    /// </summary>
    public const int MaxFieldLength = UploadInspectionStream.MaxLineBytes;

    public async IAsyncEnumerable<CsvRow> ReadAsync(Stream content, char delimiter, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var badData = false;
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = delimiter.ToString(),
            Mode = CsvMode.RFC4180,
            IgnoreBlankLines = true,
            BadDataFound = _ => badData = true,
            MaxFieldSize = MaxFieldLength,
        };

        using var text = new StreamReader(content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        using var parser = new CsvParser(text, config);

        if (!await parser.ReadAsync())
        {
            yield break;
        }

        var columns = ColumnIndexes(parser.Record ?? []);
        var width = parser.Record!.Length;
        badData = false; // a stray quote in an extra header column is not the first data row's fault

        var lastEndLine = parser.RawRow;
        while (await ReadNextAsync(parser, lastEndLine))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rawRecord = parser.RawRecord;
            var span = WithoutTerminator(rawRecord);
            var openAtEnd = CsvQuoting.EndsInsideQuotes(rawRecord, delimiter);

            // RawRow is the line the record ends on; at the end of the file inside quotes it is one past
            // the last line break, so the record's own terminator counts as well. Blank lines before
            // the record are not part of it, so they never shift the start.
            var startLine = StartLine(parser.RawRow, openAtEnd ? rawRecord : span);
            if (openAtEnd || span.Contains('\n'))
            {
                // A line break inside quotes: either a quote left open (the "record" swallowed the rows
                // after it, possibly up to a stray quote that happens to close it) or a real multi-line
                // field. The two cannot be told apart and no customer field needs a line break, so
                // reading stops here rather than lose rows without a trace.
                throw new MalformedFileException(startLine);
            }

            var record = parser.Record ?? [];
            var broken = badData || record.Length != width;
            badData = false;

            lastEndLine = parser.RawRow;
            yield return new CsvRow(startLine, span.TrimEnd('\r'), broken ? null : ToFields(record, columns));
        }
    }

    private static async Task<bool> ReadNextAsync(CsvParser parser, int lastEndLine)
    {
        try
        {
            return await parser.ReadAsync();
        }
        catch (MaxFieldSizeException)
        {
            // Memory stays bounded: the parser gives up after MaxFieldLength characters.
            throw new MalformedFileException(lastEndLine + 1);
        }
    }

    private static string WithoutTerminator(string raw) =>
        raw.EndsWith("\r\n", StringComparison.Ordinal) ? raw[..^2] : raw.EndsWith('\n') ? raw[..^1] : raw;

    private static int StartLine(int endLine, string raw) => endLine - raw.Count(c => c == '\n');

    private static int[] ColumnIndexes(string[] header)
    {
        var lookup = header.Select((name, index) => (Key: CsvHeader.Normalize(name), index))
            .GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.First().index, StringComparer.Ordinal);
        return CustomerCsvColumns.All.Select(column => lookup.TryGetValue(CsvHeader.Normalize(column), out var i)
            ? i
            : throw new InvalidDataException($"Missing column {column}.")).ToArray();
    }

    private static CustomerFields ToFields(string[] record, int[] c) => new(
        record[c[0]], record[c[1]], record[c[2]], record[c[3]], record[c[4]], record[c[5]], record[c[6]], record[c[7]]);
}
