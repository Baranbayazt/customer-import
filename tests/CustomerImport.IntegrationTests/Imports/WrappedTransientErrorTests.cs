using System.Net.Sockets;
using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CustomerImport.IntegrationTests.Imports;

/// <summary>
/// After a short outage EF Core's pooled connection is dead: the worker's first query fails with a
/// transient error that EF wraps in an InvalidOperationException. The startup reset fails once too.
/// </summary>
public sealed class WrappedTransientApiFactory : ApiFactory
{
    private int _workerFinds;
    private int _resets;

    private static Exception Outage() =>
        new InvalidOperationException("An exception has been raised that is likely due to a transient failure.",
            new NpgsqlException("Exception while reading from stream", new SocketException((int)SocketError.ConnectionReset)));

    protected override void ConfigureServices(IServiceCollection services)
    {
        var original = services.Last(d => d.ServiceType == typeof(IImportJobRepository));
        services.AddScoped<IImportJobRepository>(sp => new FailFirstWorkerFind(
            (IImportJobRepository)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!), this));
        services.AddSingleton<IImportJobQueue>(sp => new FailFirstReset(sp.GetRequiredService<ImportCompletionAwaiter>(), this));
    }

    private sealed class FailFirstWorkerFind(IImportJobRepository inner, WrappedTransientApiFactory owner) : IImportJobRepository
    {
        public Task<long> NextReferenceSequenceAsync(CancellationToken cancellationToken) => inner.NextReferenceSequenceAsync(cancellationToken);

        public Task AddAsync(ImportJob job, CancellationToken cancellationToken) => inner.AddAsync(job, cancellationToken);

        public Task<ImportJob?> FindAsync(Guid id, Guid? ownerId, CancellationToken cancellationToken) =>
            ownerId is null && Interlocked.Increment(ref owner._workerFinds) == 1
                ? throw Outage()
                : inner.FindAsync(id, ownerId, cancellationToken);

        public Task<PagedResult<ImportJob>> ListAsync(ImportJobFilter filter, CancellationToken cancellationToken) => inner.ListAsync(filter, cancellationToken);
    }

    private sealed class FailFirstReset(IImportJobQueue inner, WrappedTransientApiFactory owner) : IImportJobQueue
    {
        public Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken) => inner.ClaimNextAsync(cancellationToken);

        public Task CompleteAsync(Guid jobId, ImportStatus status, int? actualTotalRows, string? failureReason, CancellationToken cancellationToken) =>
            inner.CompleteAsync(jobId, status, actualTotalRows, failureReason, cancellationToken);

        public Task ReleaseAsync(Guid jobId, CancellationToken cancellationToken) => inner.ReleaseAsync(jobId, cancellationToken);

        public Task<int> ResetInterruptedAsync(CancellationToken cancellationToken) =>
            Interlocked.Increment(ref owner._resets) == 1
                ? throw new NpgsqlException("Exception while connecting", new SocketException((int)SocketError.ConnectionRefused))
                : inner.ResetInterruptedAsync(cancellationToken);
    }
}

public class WrappedTransientErrorTests(WrappedTransientApiFactory factory) : IClassFixture<WrappedTransientApiFactory>
{
    [Fact]
    public async Task Outage_seen_through_ef_core_returns_the_job_to_the_queue_and_a_failed_startup_reset_is_retried()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var job = await factory.UploadAndWaitAsync(client, new CsvBuilder().ValidRows(5).Build());

        job.GetProperty("status").GetString().ShouldBe("Completed");
        job.GetProperty("successRows").GetInt32().ShouldBe(5);
        job.GetProperty("failureReason").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }
}
