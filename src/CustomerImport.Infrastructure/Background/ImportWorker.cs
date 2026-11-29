using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Logging;
using CustomerImport.Application.Options;
using CustomerImport.Application.Services;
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
    ILogger<ImportWorker> logger) : BackgroundService
{
    private readonly ImportOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Workers live and die with this process, so anything still Processing has no owner (data-model S5).
        var reset = await queue.ResetInterruptedAsync(stoppingToken);
        if (reset > 0)
        {
            ImportLog.InterruptedJobsReset(logger, reset);
        }

        await Task.WhenAll(Enumerable.Range(0, _options.WorkerCount).Select(_ => RunLoopAsync(stoppingToken)));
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
            catch (Exception exception)
            {
                ImportLog.WorkerLoopFailed(logger, exception);
                await signal.WaitAsync(_options.PollInterval, stoppingToken);
            }
        }
    }

    internal async Task<bool> TryProcessNextAsync(CancellationToken stoppingToken)
    {
        if (await queue.ClaimNextAsync(stoppingToken) is not { } jobId)
        {
            return false;
        }

        await using var scope = scopes.CreateAsyncScope();
        var job = await scope.ServiceProvider.GetRequiredService<IImportJobRepository>().FindAsync(jobId, null, stoppingToken)
            ?? throw new InvalidOperationException($"Claimed job {jobId} disappeared.");

        using (logger.BeginScope(new Dictionary<string, object> { ["ImportJobId"] = job.Id, ["ReferenceNo"] = job.ReferenceNo }))
        {
            await scope.ServiceProvider.GetRequiredService<ImportProcessingService>().ProcessAsync(job, stoppingToken);
        }

        return true;
    }
}
