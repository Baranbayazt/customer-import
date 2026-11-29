using CustomerImport.Domain.Imports;

namespace CustomerImport.Application.Abstractions;

public interface IErrorReportWriter
{
    /// <summary>Writes the CSV report row by row straight to the destination (the HTTP response).</summary>
    Task WriteAsync(Stream destination, IAsyncEnumerable<ImportRowError> rows, CancellationToken cancellationToken);
}
