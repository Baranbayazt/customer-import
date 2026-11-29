using System.Collections.Concurrent;
using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Imports;

namespace CustomerImport.IntegrationTests.Fixtures;

/// <summary>
/// Wraps the real queue and completes a task when a job reaches its final state, so tests wait on
/// an event instead of sleeping or polling.
/// </summary>
public sealed class ImportCompletionAwaiter(IImportJobQueue inner) : IImportJobQueue
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> _completions = new();

    public Task WaitAsync(Guid jobId) => Completion(jobId).Task;

    public Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken) => inner.ClaimNextAsync(cancellationToken);

    public Task<int> ResetInterruptedAsync(CancellationToken cancellationToken) => inner.ResetInterruptedAsync(cancellationToken);

    public Task ReleaseAsync(Guid jobId, CancellationToken cancellationToken) => inner.ReleaseAsync(jobId, cancellationToken);

    public async Task CompleteAsync(Guid jobId, ImportStatus status, int? actualTotalRows, string? failureReason, CancellationToken cancellationToken)
    {
        await inner.CompleteAsync(jobId, status, actualTotalRows, failureReason, cancellationToken);
        Completion(jobId).TrySetResult();
    }

    private TaskCompletionSource Completion(Guid jobId) =>
        _completions.GetOrAdd(jobId, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
}
