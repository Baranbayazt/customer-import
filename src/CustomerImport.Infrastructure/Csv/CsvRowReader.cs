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

        var lastEndLine = parser.RawRow;
        while (await ReadNextAsync(parser, lastEndLine))
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Only the record's own terminator is dropped: line breaks swallowed by an open quote at the
            // end of the file are part of the record and must count.
            var span = WithoutTerminator(parser.RawRecord);
            var startLine = lastEndLine + 1;
            if (EndsInsideQuotes(parser.RawRecord, delimiter))
            {
                // Reached the end of the file inside quotes: the "record" swallowed the rows after it.
                throw new MalformedFileException(startLine);
            }

            var record = parser.Record ?? [];
            var broken = badData || record.Length != width;
            badData = false;
            if (broken && span.Contains('\n'))
            {
                // A quote opened on one line and closed by a stray quote on a later one: the lines between
                // were merged into this record. Reporting one malformed row would hide them, so stop here.
                throw new MalformedFileException(startLine);
            }

            var raw = span.TrimEnd('\r', '\n');
            lastEndLine = parser.RawRow;
            yield return new CsvRow(StartLine(parser.RawRow, raw), raw, broken ? null : ToFields(record, columns));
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

    // RFC 4180: a quote opens a quoted field only at the start of a field ("" inside it is an escaped
    // quote). If the record ends while such a field is still open, the parser ran into the end of the
    // file. A quote in the middle of a field is plain bad data and only breaks its own row.
    private static bool EndsInsideQuotes(string raw, char delimiter)
    {
        var inQuotes = false;
        var atFieldStart = true;
        for (var i = 0; i < raw.Length; i++)
        {
            var c = raw[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < raw.Length && raw[i + 1] == '"')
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

    // RawRow is the line where the record ends; a quoted field may span several lines.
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
