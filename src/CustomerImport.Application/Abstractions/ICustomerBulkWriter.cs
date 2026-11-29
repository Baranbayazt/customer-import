using CustomerImport.Application.Imports;

namespace CustomerImport.Application.Abstractions;

public interface ICustomerBulkWriter
{
    /// <summary>
    /// Writes customers, error rows, counters and the checkpoint in one transaction: either all of
    /// it is committed or none of it is.
    /// </summary>
    Task<BatchResult> WriteBatchAsync(ImportBatch batch, CancellationToken cancellationToken);
}
