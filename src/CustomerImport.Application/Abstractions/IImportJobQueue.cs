using CustomerImport.Domain.Imports;

namespace CustomerImport.Application.Abstractions;

/// <summary>The import_jobs table used as a work queue.</summary>
public interface IImportJobQueue
{
    /// <summary>Atomically moves the oldest pending job to Processing; null when there is none.</summary>
    Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken);

    /// <param name="actualTotalRows">Real record count when the whole file was read; null keeps the upload estimate.</param>
    Task CompleteAsync(Guid jobId, ImportStatus status, int? actualTotalRows, string? failureReason, CancellationToken cancellationToken);

    /// <summary>Puts a Processing job back to Pending; it continues after its last committed row.</summary>
    Task ReleaseAsync(Guid jobId, CancellationToken cancellationToken);

    /// <summary>At startup: jobs still marked Processing lost their worker with the previous process.</summary>
    Task<int> ResetInterruptedAsync(CancellationToken cancellationToken);
}

public interface IImportJobSignal
{
    /// <summary>Wakes an idle worker so a new upload starts without waiting for the poll interval.</summary>
    void Notify();
}
