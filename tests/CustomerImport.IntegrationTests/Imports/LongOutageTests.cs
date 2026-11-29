using System.Net.Sockets;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Imports;
using CustomerImport.Domain.Imports;
using CustomerImport.Infrastructure.Bulk;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CustomerImport.IntegrationTests.Imports;

internal static class Outage
{
    public static NpgsqlException Error() => new("Exception while connecting", new SocketException((int)SocketError.ConnectionRefused));
}

/// <summary>The database stays away long enough that handing the job back fails six times in a row.</summary>
public sealed class LongOutageApiFactory : ApiFactory
{
    private int _writes;
    private int _releases;

    protected override IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?> { ["Import:TransientBackoff"] = "00:00:00.010" };

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ICustomerBulkWriter>(sp => new FailFirst(ActivatorUtilities.CreateInstance<NpgsqlCustomerBulkWriter>(sp), this));
        services.AddSingleton<IImportJobQueue>(sp => new SlowRelease(sp.GetRequiredService<ImportCompletionAwaiter>(), this));
    }

    private sealed class FailFirst(ICustomerBulkWriter inner, LongOutageApiFactory owner) : ICustomerBulkWriter
    {
        public Task<BatchResult> WriteBatchAsync(ImportBatch batch, CancellationToken cancellationToken) =>
            Interlocked.Increment(ref owner._writes) == 1 ? throw Outage.Error() : inner.WriteBatchAsync(batch, cancellationToken);
    }

    private sealed class SlowRelease(IImportJobQueue inner, LongOutageApiFactory owner) : IImportJobQueue
    {
        public Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken) => inner.ClaimNextAsync(cancellationToken);

        public Task CompleteAsync(Guid jobId, ImportStatus status, int? actualTotalRows, string? failureReason, CancellationToken cancellationToken) =>
            inner.CompleteAsync(jobId, status, actualTotalRows, failureReason, cancellationToken);

        public Task ReleaseAsync(Guid jobId, CancellationToken cancellationToken) =>
            Interlocked.Increment(ref owner._releases) <= 6 ? throw Outage.Error() : inner.ReleaseAsync(jobId, cancellationToken);

        public Task<int> ResetInterruptedAsync(CancellationToken cancellationToken) => inner.ResetInterruptedAsync(cancellationToken);
    }
}

public class LongOutageTests(LongOutageApiFactory factory) : IClassFixture<LongOutageApiFactory>
{
    [Fact]
    public async Task Job_is_handed_back_however_long_the_outage_and_then_finishes()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var job = await factory.UploadAndWaitAsync(client, new CsvBuilder().ValidRows(5).Build());

        job.GetProperty("status").GetString().ShouldBe("Completed");
        job.GetProperty("successRows").GetInt32().ShouldBe(5);
    }
}

/// <summary>A "transient" error that never goes away, such as a trigger that always fails with 40001.</summary>
public sealed class PersistentTransientApiFactory : ApiFactory
{
    public int Writes;

    protected override IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>
    {
        ["Import:TransientBackoff"] = "00:00:00.010",
        ["Import:TransientRetryLimit"] = "3",
    };

    protected override void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton<ICustomerBulkWriter>(_ => new AlwaysFails(this));

    private sealed class AlwaysFails(PersistentTransientApiFactory owner) : ICustomerBulkWriter
    {
        public Task<BatchResult> WriteBatchAsync(ImportBatch batch, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref owner.Writes);
            throw Outage.Error();
        }
    }
}

public class PersistentTransientTests(PersistentTransientApiFactory factory) : IClassFixture<PersistentTransientApiFactory>
{
    [Fact]
    public async Task Job_ends_with_a_reason_after_the_retry_limit_instead_of_cycling_forever()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var job = await factory.UploadAndWaitAsync(client, new CsvBuilder().ValidRows(5).Build());

        job.GetProperty("status").GetString().ShouldBe("Failed");
        job.GetProperty("failureReason").GetString().ShouldBe(ImportFailureReasons.DatabaseUnavailable);
        factory.Writes.ShouldBe(3);
    }
}

/// <summary>The startup reset keeps failing with an error that is not transient.</summary>
public sealed class BrokenResetApiFactory : ApiFactory
{
    protected override void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton<IImportJobQueue>(sp => new BrokenReset(sp.GetRequiredService<ImportCompletionAwaiter>()));

    private sealed class BrokenReset(IImportJobQueue inner) : IImportJobQueue
    {
        public Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken) => inner.ClaimNextAsync(cancellationToken);

        public Task CompleteAsync(Guid jobId, ImportStatus status, int? actualTotalRows, string? failureReason, CancellationToken cancellationToken) =>
            inner.CompleteAsync(jobId, status, actualTotalRows, failureReason, cancellationToken);

        public Task ReleaseAsync(Guid jobId, CancellationToken cancellationToken) => inner.ReleaseAsync(jobId, cancellationToken);

        public Task<int> ResetInterruptedAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("permission denied");
    }
}

public class BrokenResetTests(BrokenResetApiFactory factory) : IClassFixture<BrokenResetApiFactory>
{
    [Fact]
    public async Task New_uploads_are_still_processed_when_the_startup_reset_cannot_run()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var job = await factory.UploadAndWaitAsync(client, new CsvBuilder().ValidRows(2).Build());

        job.GetProperty("status").GetString().ShouldBe("Completed");
    }
}
