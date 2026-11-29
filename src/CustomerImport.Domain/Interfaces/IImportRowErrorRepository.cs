using CustomerImport.Domain.Imports;

namespace CustomerImport.Domain.Interfaces;

public sealed record ErrorCodeCount(string Code, int Count);

public interface IImportRowErrorRepository
{
    /// <summary>Keyset page: rows after <paramref name="afterRow"/>, in row order.</summary>
    Task<IReadOnlyList<ImportRowError>> ListPageAsync(Guid jobId, int afterRow, int take, ImportErrorType? type, CancellationToken cancellationToken);

    /// <summary>Every error of a job, streamed in row order without loading them all.</summary>
    IAsyncEnumerable<ImportRowError> StreamAsync(Guid jobId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ErrorCodeCount>> CountByCodeAsync(Guid jobId, CancellationToken cancellationToken);
}
