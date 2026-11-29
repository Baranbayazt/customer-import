using CustomerImport.Application.Imports;
using CustomerImport.Domain.Validation;
using CustomerImport.Infrastructure.Bulk;
using CustomerImport.IntegrationTests.Fixtures;
using Npgsql;

namespace CustomerImport.IntegrationTests.Concurrency;

/// <summary>
/// T079: two files containing the same customers in opposite order are written at the same time.
/// Inserting in file order makes the two transactions take the unique-index locks in opposite
/// order and deadlock; inserting in national_id order cannot.
/// </summary>
public class ConcurrentFilesTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private const int Customers = 2_000;
    private const int Iterations = 20;

    private static ValidCustomerRow Row(int rowNumber, string nationalId) => new(rowNumber, $"raw {rowNumber}", new ValidCustomer(
        $"C{rowNumber}", "Ayşe", "Yılmaz", nationalId, "a@ornek.com", "+905321234567", new DateOnly(1990, 1, 1), new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task Overlapping_files_in_reverse_order_never_deadlock_and_import_each_customer_once()
    {
        await using var dataSource = NpgsqlDataSource.Create(fixture.Database.ConnectionString);
        var writer = new NpgsqlCustomerBulkWriter(dataSource, TimeProvider.System);

        for (var iteration = 0; iteration < Iterations; iteration++)
        {
            var ids = Enumerable.Range(0, Customers).Select(_ => CsvBuilder.NextNationalId()).ToList();
            var first = await JobSeed.JobAsync(fixture.Database);
            var second = await JobSeed.JobAsync(fixture.Database);
            var forward = new ImportBatch(first.Id, ids.Select((id, i) => Row(i + 2, id)).ToList(), [], Customers + 1);
            var backward = new ImportBatch(second.Id, Enumerable.Reverse(ids).Select((id, i) => Row(i + 2, id)).ToList(), [], Customers + 1);
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var results = await Task.WhenAll(
                Task.Run(async () => { await start.Task; return await writer.WriteBatchAsync(forward, CancellationToken.None); }),
                Task.Run(async () => { await start.Task; return await writer.WriteBatchAsync(backward, CancellationToken.None); }),
                Task.Run(() => start.SetResult()).ContinueWith(_ => new BatchResult(0, 0, 0), TaskScheduler.Default));

            results[0].Inserted.ShouldBe(Customers - results[1].Inserted, $"iteration {iteration}");
            (results[0].Inserted + results[0].Duplicate).ShouldBe(Customers);
            (results[1].Inserted + results[1].Duplicate).ShouldBe(Customers);
            var stored = await fixture.Database.ScalarAsync<long>(
                $"SELECT count(*) FROM customers WHERE source_import_job_id IN ('{first.Id}', '{second.Id}')");
            stored.ShouldBe(Customers);
        }
    }
}
