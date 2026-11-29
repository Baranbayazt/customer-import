using System.Collections.Concurrent;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Imports;
using CustomerImport.Application.Logging;
using CustomerImport.Application.Options;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Background;

/// <summary>
/// Runs <see cref="ImportOptions.WorkerCount"/> loops in the API process. Each loop claims a job,
/// processes it, and only waits (for a signal or the poll interval) when the queue is empty.
/// </summary>
public sealed class ImportWorker(
    IServiceScopeFactory scopes,
    IImportJobQueue queue,
    ImportJobSignal signal,
    IOptions<ImportOptions> options,
    TimeProvider clock,
    ILogger<ImportWorker> logger) : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5)];

    private readonly ImportOptions _options = options.Value;

    // Transient failures in a row per job, shared by all loops of this process.
    private readonly ConcurrentDictionary<Guid, int> _transientFailures = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Workers live and die with this process, so anything still Processing has no owner (data-model S5).
        var reset = await ResetInterruptedAsync(stoppingToken);
        if (reset > 0)
        {
            ImportLog.InterruptedJobsReset(logger, reset);
        }

        await Task.WhenAll(Enumerable.Range(0, _options.WorkerCount).Select(_ => RunLoopAsync(stoppingToken)));
    }

    // A database that is not reachable yet at startup must not stop the whole host.
    private async Task<int> ResetInterruptedAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            try
            {
                return await queue.ResetInterruptedAsync(stoppingToken);
            }
            catch (Exception exception) when (TransientErrors.IsTransient(exception) && !stoppingToken.IsCancellationRequested)
            {
                ImportLog.ResetFailed(logger, exception);
                await Task.Delay(_options.TransientBackoff, clock, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // Retrying a permanent error would keep every worker idle; new uploads still get processed
                // and the jobs left Processing are reset at the next start that works.
                ImportLog.ResetSkipped(logger, exception);
                return 0;
            }
        }
    }

    private async Task RunLoopAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await TryProcessNextAsync(stoppingToken))
                {
                    await signal.WaitAsync(_options.PollInterval, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                ImportLog.WorkerLoopFailed(logger, exception);
                await WaitAfterFailureAsync(stoppingToken);
            }
            catch (Exception)
            {
                // Shutdown: a failure caused by the stop itself; the job stays Processing and is resumed.
                break;
            }
        }
    }

    private async Task WaitAfterFailureAsync(CancellationToken stoppingToken)
    {
        try
        {
            // At least the transient back-off: a very short poll interval must not turn an outage into a
            // stream of failure logs.
            var wait = _options.PollInterval > _options.TransientBackoff ? _options.PollInterval : _options.TransientBackoff;
            await signal.WaitAsync(wait, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping while waiting is a normal end of the loop, not a crash.
        }
    }

    internal async Task<bool> TryProcessNextAsync(CancellationToken stoppingToken)
    {
        if (await queue.ClaimNextAsync(stoppingToken) is not { } jobId)
        {
            return false;
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var job = await scope.ServiceProvider.GetRequiredService<IImportJobRepository>().FindAsync(jobId, null, stoppingToken)
                ?? throw new InvalidOperationException($"Claimed job {jobId} disappeared.");

            using (logger.BeginScope(new Dictionary<string, object> { ["ImportJobId"] = job.Id, ["ReferenceNo"] = job.ReferenceNo }))
            {
                await scope.ServiceProvider.GetRequiredService<ImportProcessingService>().ProcessAsync(job, stoppingToken);
            }

            _transientFailures.TryRemove(jobId, out _);
        }
        catch (Exception exception) when (TransientErrors.IsTransient(exception) && !stoppingToken.IsCancellationRequested)
        {
            ImportLog.TransientFailure(logger, exception, jobId);
            var failures = _transientFailures.AddOrUpdate(jobId, 1, (_, count) => count + 1);
            if (failures >= _options.TransientRetryLimit)
            {
                // The same "transient" error every time (a lock that never clears, a failing trigger):
                // end the job with its committed rows instead of cycling forever.
                _transientFailures.TryRemove(jobId, out _);
                await RetryAsync(() => GiveUpAsync(jobId), e => ImportLog.OutcomeNotRecorded(logger, e, jobId), stoppingToken);
                return true;
            }

            // Wait while still holding the job, so no other loop claims it straight back, then hand it
            // back however long the database takes to return.
            await Task.Delay(Backoff(failures), clock, stoppingToken);
            await ReleaseAsync(jobId, stoppingToken);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            // Without this the job would stay Processing until the next restart (S5 only runs at startup).
            ImportLog.OutcomeNotRecorded(logger, exception, jobId);
            await RetryAsync(() => AbandonAsync(jobId), e => ImportLog.OutcomeNotRecorded(logger, e, jobId), stoppingToken);
        }

        return true;
    }

    // The usual cause is a short database outage, so updating the job is retried a few times. If the
    // database stays down longer, the job is reset at the next start (data-model S5).
    // Shutdown ends the retries; whatever is left Processing is reset at the next start.
    private async Task RetryAsync(Func<Task> update, Action<Exception> logFailure, CancellationToken stoppingToken)
    {
        foreach (var delay in RetryDelays)
        {
            await Task.Delay(delay, clock, stoppingToken);
            try
            {
                await update();
                return;
            }
            catch (Exception exception)
            {
                logFailure(exception);
            }
        }
    }

    private TimeSpan Backoff(int failures) =>
        _options.TransientBackoff * Math.Min(16, 1 << Math.Min(failures - 1, 4));

    private async Task ReleaseAsync(Guid jobId, CancellationToken stoppingToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await queue.ReleaseAsync(jobId, CancellationToken.None);
                return;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                ImportLog.ReleaseRetry(logger, exception, jobId);
                await Task.Delay(Backoff(attempt), clock, stoppingToken);
            }
        }
    }

    private async Task GiveUpAsync(Guid jobId)
    {
        await using var scope = scopes.CreateAsyncScope();
        var job = await scope.ServiceProvider.GetRequiredService<IImportJobRepository>().FindAsync(jobId, null, CancellationToken.None);
        if (job is not null)
        {
            var status = job.SuccessRows > 0 ? ImportStatus.PartiallyCompleted : ImportStatus.Failed;
            await queue.CompleteAsync(jobId, status, null, ImportFailureReasons.DatabaseUnavailable, CancellationToken.None);
        }
    }

    private async Task AbandonAsync(Guid jobId)
    {
        await using var scope = scopes.CreateAsyncScope();
        var job = await scope.ServiceProvider.GetRequiredService<IImportJobRepository>().FindAsync(jobId, null, CancellationToken.None);
        if (job is not null)
        {
            await queue.CompleteAsync(jobId, ImportOutcome.Decide(job.TotalRows, job.SuccessRows), null, ImportFailureReasons.OutcomeNotRecorded, CancellationToken.None);
        }
    }
}
