using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Imports;

namespace CustomerImport.Infrastructure.Csv;

/// <summary>
/// UTF-8 with BOM (so Excel shows Turkish characters), CRLF line endings, codes joined with '|'.
/// Asynchronous all the way: the destination is the HTTP response, which forbids synchronous I/O.
/// </summary>
public sealed class CsvErrorReportWriter : IErrorReportWriter
{
    private static readonly string[] Header = ["Row Number", "Error Type", "Error Codes", "Error Message", "Raw Line"];

    public async Task WriteAsync(Stream destination, IAsyncEnumerable<ImportRowError> rows, CancellationToken cancellationToken)
    {
        // The first row is read before anything is written: if the query fails, the response has not
        // started yet and the client gets a proper error instead of a cut-off download.
        await using var pending = rows.GetAsyncEnumerator(cancellationToken);
        var hasRow = await pending.MoveNextAsync();

        await using var text = new StreamWriter(destination, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), bufferSize: 65_536, leaveOpen: true);
        await using var csv = new CsvWriter(text, new CsvConfiguration(CultureInfo.InvariantCulture) { NewLine = "\r\n" });

        foreach (var name in Header)
        {
            csv.WriteField(name);
        }

        await csv.NextRecordAsync();

        for (; hasRow; hasRow = await pending.MoveNextAsync())
        {
            var row = pending.Current;
            csv.WriteField(row.RowNumber);
            csv.WriteField(row.ErrorType.ToString());
            csv.WriteField(string.Join('|', row.ErrorCodes));
            csv.WriteField(SpreadsheetSafe.Escape(row.ErrorMessage));
            csv.WriteField(SpreadsheetSafe.EscapeEmbedded(row.RawLine));
            await csv.NextRecordAsync();
        }

        await csv.FlushAsync();
        await text.FlushAsync(cancellationToken);
    }
}
