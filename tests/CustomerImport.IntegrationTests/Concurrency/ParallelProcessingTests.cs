using System.Text.Json;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Imports;
using CustomerImport.Domain.Imports;
using CustomerImport.Infrastructure.Bulk;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerImport.IntegrationTests.Concurrency;

/// <summary>Holds every batch at a gate until the test has seen enough workers busy at once.</summary>
public sealed class GatedWriter(ICustomerBulkWriter inner) : ICustomerBulkWriter
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _threeInside = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _inside;

    public Task ThreeInside => _threeInside.Task;

    public void Open() => _gate.TrySetResult();

    public async Task<BatchResult> WriteBatchAsync(ImportBatch batch, CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _inside) >= 3)
        {
            _threeInside.TrySetResult();
        }

        await _gate.Task.WaitAsync(cancellationToken);
        return await inner.WriteBatchAsync(batch, cancellationToken);
    }
}

public sealed class GatedApiFactory : ApiFactory
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(sp => new GatedWriter(ActivatorUtilities.CreateInstance<NpgsqlCustomerBulkWriter>(sp)));
        services.AddSingleton<ICustomerBulkWriter>(sp => sp.GetRequiredService<GatedWriter>());
    }
}

public class ParallelProcessingTests(GatedApiFactory factory) : IClassFixture<GatedApiFactory>
{
    [Fact]
    public async Task Three_files_are_processed_at_the_same_time()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var gate = factory.Services.GetRequiredService<GatedWriter>();
        var awaiter = factory.Services.GetRequiredService<ImportCompletionAwaiter>();

        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var response = await ApiFactory.UploadAsync(client, new CsvBuilder().ValidRows(10).Build());
            ids.Add(JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid());
        }

        await gate.ThreeInside.WaitAsync(TimeSpan.FromSeconds(30));
        var processing = await factory.Database.ScalarAsync<long>(
            $"SELECT count(*) FROM import_jobs WHERE status = 'Processing' AND id IN ('{string.Join("','", ids)}')");
        gate.Open();
        await Task.WhenAll(ids.Select(id => awaiter.WaitAsync(id))).WaitAsync(TimeSpan.FromSeconds(30));

        processing.ShouldBe(3); // SC-007
        (await factory.Database.ScalarAsync<long>(
            $"SELECT count(*) FROM import_jobs WHERE status = 'Completed' AND id IN ('{string.Join("','", ids)}')")).ShouldBe(3);
    }
}

/// <summary>A job left Processing by a previous process is picked up when the host starts (data-model S5).</summary>
public sealed class OrphanedJobApiFactory : ApiFactory
{
    public ImportJob Orphan { get; private set; } = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        var operatorId = await JobSeed.UserAsync(Database);
        Orphan = await JobSeed.JobAsync(Database, ImportStatus.Processing, owner: operatorId);
        Directory.CreateDirectory(StoragePath);
        var path = Path.Combine(StoragePath, Orphan.StoredFileName);
        await File.WriteAllTextAsync(path, new CsvBuilder().ValidRows(4).Build());
        await Database.ExecuteAsync($"UPDATE import_jobs SET file_size_bytes = {new FileInfo(path).Length} WHERE id = '{Orphan.Id}'");
    }
}

public class StartupResumeTests(OrphanedJobApiFactory factory) : IClassFixture<OrphanedJobApiFactory>
{
    [Fact]
    public async Task Job_orphaned_by_a_restart_is_finished_after_startup()
    {
        _ = factory.CreateClient(); // starts the host and its worker

        await factory.Services.GetRequiredService<ImportCompletionAwaiter>().WaitAsync(factory.Orphan.Id).WaitAsync(TimeSpan.FromSeconds(30));

        (await factory.Database.ScalarAsync<string>($"SELECT status || '|' || success_rows FROM import_jobs WHERE id = '{factory.Orphan.Id}'"))
            .ShouldBe("Completed|4");
    }
}
