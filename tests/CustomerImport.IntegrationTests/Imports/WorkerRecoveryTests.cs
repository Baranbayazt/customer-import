using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Imports;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerImport.IntegrationTests.Imports;

/// <summary>Fails the first two attempts to record a job's outcome, as a short database outage would.</summary>
public sealed class FlakyCompletionApiFactory : ApiFactory
{
    protected override void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton<IImportJobQueue>(sp => new FailFirstCompletion(sp.GetRequiredService<ImportCompletionAwaiter>()));

    private sealed class FailFirstCompletion(IImportJobQueue inner) : IImportJobQueue
    {
        private int _completions;

        public Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken) => inner.ClaimNextAsync(cancellationToken);

        public Task<int> ResetInterruptedAsync(CancellationToken cancellationToken) => inner.ResetInterruptedAsync(cancellationToken);

        public Task ReleaseAsync(Guid jobId, CancellationToken cancellationToken) => inner.ReleaseAsync(jobId, cancellationToken);

    public Task ReleaseAsync(Guid jobId, CancellationToken cancellationToken) => inner.ReleaseAsync(jobId, cancellationToken);

        public Task CompleteAsync(Guid jobId, ImportStatus status, int? actualTotalRows, string? failureReason, CancellationToken cancellationToken) =>
            Interlocked.Increment(ref _completions) <= 2
                ? throw new InvalidOperationException("database unavailable")
                : inner.CompleteAsync(jobId, status, actualTotalRows, failureReason, cancellationToken);
    }
}

public class WorkerRecoveryTests(FlakyCompletionApiFactory factory) : IClassFixture<FlakyCompletionApiFactory>
{
    [Fact]
    public async Task Job_whose_outcome_could_not_be_recorded_does_not_stay_processing()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var job = await factory.UploadAndWaitAsync(client, new CsvBuilder().ValidRows(3).Build());

        job.GetProperty("status").GetString().ShouldBe("Completed");
        job.GetProperty("successRows").GetInt32().ShouldBe(3);
        job.GetProperty("failureReason").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}
