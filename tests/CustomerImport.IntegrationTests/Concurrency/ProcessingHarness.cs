using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Imports;
using CustomerImport.Application.Options;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Validation;
using CustomerImport.Infrastructure.Bulk;
using CustomerImport.Infrastructure.Csv;
using CustomerImport.Infrastructure.Persistence.Repositories;
using CustomerImport.Infrastructure.Queue;
using CustomerImport.Infrastructure.Storage;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace CustomerImport.IntegrationTests.Concurrency;

/// <summary>The real processing pipeline wired by hand, so a test can swap in a failing writer.</summary>
public sealed class ProcessingHarness : IAsyncDisposable
{
    private readonly TestDatabase _db;

    public ProcessingHarness(TestDatabase db, int batchSize)
    {
        _db = db;
        DataSource = NpgsqlDataSource.Create(db.ConnectionString);
        Storage = new LocalFileStorage(Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { RootPath = Root }));
        Queue = new PostgresImportJobQueue(DataSource, TimeProvider.System);
        Writer = new NpgsqlCustomerBulkWriter(DataSource, TimeProvider.System);
        BatchSize = batchSize;
    }

    public string Root { get; } = Path.Combine(Path.GetTempPath(), "harness-" + Guid.NewGuid().ToString("N"));

    public NpgsqlDataSource DataSource { get; }

    public LocalFileStorage Storage { get; }

    public PostgresImportJobQueue Queue { get; }

    public NpgsqlCustomerBulkWriter Writer { get; }

    public int BatchSize { get; }

    public ImportProcessingService Processor(ICustomerBulkWriter writer) => new(
        Storage, new CsvRowReader(), new CustomerRowValidator(TimeProvider.System), writer, Queue,
        Microsoft.Extensions.Options.Options.Create(new ImportOptions { BatchSize = BatchSize }),
        NullLogger<ImportProcessingService>.Instance);

    public async Task<CustomerImport.Domain.Imports.ImportJob> LoadAsync(Guid id)
    {
        await using var context = _db.CreateContext();
        return (await new ImportJobRepository(context).FindAsync(id, null, CancellationToken.None))!;
    }

    public async Task WriteFileAsync(string storedName, string content)
    {
        Directory.CreateDirectory(Root);
        var path = Path.Combine(Root, storedName);
        await File.WriteAllTextAsync(path, content);
        // The processor checks the stored file against the size recorded at upload.
        await _db.ExecuteAsync($"UPDATE import_jobs SET file_size_bytes = {new FileInfo(path).Length} WHERE stored_file_name = '{storedName}'");
    }

    public async ValueTask DisposeAsync()
    {
        await DataSource.DisposeAsync();
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}

/// <summary>Simulates the process dying after N committed batches: the next batch is cancelled mid-flight.</summary>
public sealed class CrashingWriter(ICustomerBulkWriter inner, int batchesBeforeCrash, CancellationTokenSource process) : ICustomerBulkWriter
{
    private int _batches;

    public async Task<BatchResult> WriteBatchAsync(ImportBatch batch, CancellationToken cancellationToken)
    {
        if (++_batches > batchesBeforeCrash)
        {
            await process.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
        }

        return await inner.WriteBatchAsync(batch, cancellationToken);
    }
}
