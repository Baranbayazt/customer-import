using CustomerImport.Domain.Imports;
using CustomerImport.Infrastructure.Queue;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace CustomerImport.IntegrationTests.Queue;

public class PostgresImportJobQueueTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private readonly TestDatabase _db = fixture.Database;
    private NpgsqlDataSource _dataSource = null!;
    private PostgresImportJobQueue _sut = null!;

    public async Task InitializeAsync()
    {
        _dataSource = NpgsqlDataSource.Create(_db.ConnectionString);
        _sut = new PostgresImportJobQueue(_dataSource, new FakeTimeProvider(Now));
        // Each test starts from an empty queue.
        await _db.ExecuteAsync("UPDATE import_jobs SET status = 'Failed' WHERE status IN ('Pending', 'Processing')");
    }

    public async Task DisposeAsync() => await _dataSource.DisposeAsync();

    [Fact]
    public async Task Claims_the_oldest_pending_job_and_marks_it_processing()
    {
        var newer = await JobSeed.JobAsync(_db, ImportStatus.Pending, Now.AddMinutes(-1));
        var older = await JobSeed.JobAsync(_db, ImportStatus.Pending, Now.AddMinutes(-5));

        var claimed = await _sut.ClaimNextAsync(CancellationToken.None);

        claimed.ShouldBe(older.Id);
        (await _db.ScalarAsync<string>($"SELECT status || '|' || (started_at = '{Now:O}'::timestamptz) FROM import_jobs WHERE id = '{older.Id}'"))
            .ShouldBe("Processing|true");
        (await _sut.ClaimNextAsync(CancellationToken.None)).ShouldBe(newer.Id);
        (await _sut.ClaimNextAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task Job_locked_by_another_transaction_is_skipped_without_waiting()
    {
        var first = await JobSeed.JobAsync(_db, ImportStatus.Pending, Now.AddMinutes(-5));
        var second = await JobSeed.JobAsync(_db, ImportStatus.Pending, Now.AddMinutes(-1));
        await using var other = await _dataSource.OpenConnectionAsync();
        await using var tx = await other.BeginTransactionAsync();
        await using (var lockRow = new NpgsqlCommand($"SELECT id FROM import_jobs WHERE id = '{first.Id}' FOR UPDATE", other, tx))
        {
            await lockRow.ExecuteScalarAsync();
        }

        var claimed = await _sut.ClaimNextAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        claimed.ShouldBe(second.Id);
        await tx.RollbackAsync();
    }

    [Fact]
    public async Task Concurrent_claims_never_return_the_same_job()
    {
        var jobs = new List<Guid>();
        for (var i = 0; i < 10; i++)
        {
            jobs.Add((await JobSeed.JobAsync(_db, ImportStatus.Pending, Now.AddSeconds(-i))).Id);
        }

        var claims = await Task.WhenAll(Enumerable.Range(0, 15).Select(_ => Task.Run(() => _sut.ClaimNextAsync(CancellationToken.None))));

        var claimed = claims.Where(c => c is not null).Select(c => c!.Value).ToList();
        claimed.Count.ShouldBe(10);
        claimed.Distinct().Count().ShouldBe(10);
        claimed.ShouldBeSubsetOf(jobs);
    }

    [Fact]
    public async Task Complete_sets_final_fields_and_corrects_total_only_when_given()
    {
        var corrected = await JobSeed.JobAsync(_db);
        var kept = await JobSeed.JobAsync(_db);

        await _sut.CompleteAsync(corrected.Id, ImportStatus.Completed, 7, null, CancellationToken.None);
        await _sut.CompleteAsync(kept.Id, ImportStatus.Failed, null, "Dosya okunamadı.", CancellationToken.None);

        (await _db.ScalarAsync<string>($"SELECT concat_ws('|', status, total_rows, completed_at = '{Now:O}'::timestamptz, modified_date = completed_at, coalesce(failure_reason, '-')) FROM import_jobs WHERE id = '{corrected.Id}'"))
            .ShouldBe("Completed|7|t|t|-");
        (await _db.ScalarAsync<string>($"SELECT concat_ws('|', status, total_rows, failure_reason) FROM import_jobs WHERE id = '{kept.Id}'"))
            .ShouldBe("Failed|10|Dosya okunamadı.");
    }

    [Fact]
    public async Task Complete_ignores_jobs_that_are_not_processing()
    {
        var job = await JobSeed.JobAsync(_db, ImportStatus.Completed);

        await _sut.CompleteAsync(job.Id, ImportStatus.Failed, 1, "x", CancellationToken.None);

        (await _db.ScalarAsync<string>($"SELECT status FROM import_jobs WHERE id = '{job.Id}'")).ShouldBe("Completed");
    }

    [Fact]
    public async Task Release_returns_a_processing_job_to_the_queue_and_leaves_finished_jobs_alone()
    {
        var processing = await JobSeed.JobAsync(_db, ImportStatus.Processing, Now.AddMinutes(-5));
        var done = await JobSeed.JobAsync(_db, ImportStatus.Completed, Now.AddMinutes(-5));

        await _sut.ReleaseAsync(processing.Id, CancellationToken.None);
        await _sut.ReleaseAsync(done.Id, CancellationToken.None);

        (await _db.ScalarAsync<string>($"SELECT status FROM import_jobs WHERE id = '{processing.Id}'")).ShouldBe("Pending");
        (await _db.ScalarAsync<string>($"SELECT status FROM import_jobs WHERE id = '{done.Id}'")).ShouldBe("Completed");
    }
}
