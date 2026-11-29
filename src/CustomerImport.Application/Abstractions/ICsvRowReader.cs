using CustomerImport.Domain.Validation;

namespace CustomerImport.Application.Abstractions;

/// <param name="RowNumber">Physical line where the record starts (header is line 1).</param>
/// <param name="Fields">Null when the row is structurally broken (column count, quotes).</param>
public sealed record CsvRow(int RowNumber, string RawLine, CustomerFields? Fields);

/// <summary>
/// The file cannot be read past <see cref="RowNumber"/> (e.g. a quote that is never closed would
/// otherwise turn the rest of the file into one giant field).
/// </summary>
public sealed class MalformedFileException(int rowNumber)
    : Exception($"The file cannot be read past row {rowNumber}.")
{
    public int RowNumber { get; } = rowNumber;
}

public interface ICsvRowReader
{
    /// <summary>Streams records one at a time; the file is never loaded as a whole.</summary>
    IAsyncEnumerable<CsvRow> ReadAsync(Stream content, char delimiter, CancellationToken cancellationToken);
}
