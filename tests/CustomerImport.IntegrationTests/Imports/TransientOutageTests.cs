using System.Net.Sockets;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Imports;
using CustomerImport.Infrastructure.Bulk;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CustomerImport.IntegrationTests.Imports;

/// <summary>The second batch write fails once with a connection error, as a short database restart would.</summary>
public sealed class TransientOutageApiFactory : ApiFactory
{
    protected override IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?> { ["Import:BatchSize"] = "100" };

    protected override void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton<ICustomerBulkWriter>(sp => new FailSecondBatchOnce(ActivatorUtilities.CreateInstance<NpgsqlCustomerBulkWriter>(sp)));

    private sealed class FailSecondBatchOnce(ICustomerBulkWriter inner) : ICustomerBulkWriter
    {
        private int _writes;

        public Task<BatchResult> WriteBatchAsync(ImportBatch batch, CancellationToken cancellationToken) =>
            Interlocked.Increment(ref _writes) == 2
                ? throw new NpgsqlException("Exception while reading from stream", new SocketException((int)SocketError.ConnectionReset))
                : inner.WriteBatchAsync(batch, cancellationToken);
    }
}

public class TransientOutageTests(TransientOutageApiFactory factory) : IClassFixture<TransientOutageApiFactory>
{
    [Fact]
    public async Task Connection_error_mid_import_resumes_from_the_checkpoint_instead_of_ending_the_job()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var job = await factory.UploadAndWaitAsync(client, new CsvBuilder().ValidRows(250).Build());

        job.GetProperty("status").GetString().ShouldBe("Completed");
        job.GetProperty("successRows").GetInt32().ShouldBe(250);
        job.GetProperty("processedRows").GetInt32().ShouldBe(250);
        job.GetProperty("failureReason").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        (await factory.Database.ScalarAsync<long>("SELECT count(*) FROM customers")).ShouldBe(250);
    }
}
