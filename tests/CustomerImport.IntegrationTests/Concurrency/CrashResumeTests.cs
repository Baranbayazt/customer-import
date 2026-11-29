using CustomerImport.Domain.Imports;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Concurrency;

public class CrashResumeTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task Interrupted_job_resumes_after_its_last_committed_batch_without_losing_or_repeating_rows()
    {
        await using var harness = new ProcessingHarness(fixture.Database, batchSize: 100);
        var seeded = await JobSeed.JobAsync(fixture.Database);
        await harness.WriteFileAsync(seeded.StoredFileName, new CsvBuilder().ValidRows(450).Raw("bad,row").Build());
        var job = await harness.LoadAsync(seeded.Id); // with the size of the file just written

        using var process = new CancellationTokenSource();
        await Should.ThrowAsync<OperationCanceledException>(() =>
            harness.Processor(new CrashingWriter(harness.Writer, batchesBeforeCrash: 2, process)).ProcessAsync(job, process.Token));

        (await fixture.Database.ScalarAsync<string>($"SELECT status || '|' || last_committed_row || '|' || success_rows FROM import_jobs WHERE id = '{job.Id}'"))
            .ShouldBe("Processing|201|200");

        // Restart: the startup step returns orphaned jobs to the queue and a worker claims it again.
        await harness.Queue.ResetInterruptedAsync(CancellationToken.None);
        (await harness.Queue.ClaimNextAsync(CancellationToken.None)).ShouldBe(job.Id);
        await harness.Processor(harness.Writer).ProcessAsync(await harness.LoadAsync(job.Id), CancellationToken.None);

        var resumed = await harness.LoadAsync(job.Id);
        resumed.Status.ShouldBe(ImportStatus.PartiallyCompleted);
        resumed.SuccessRows.ShouldBe(450);
        resumed.InvalidRows.ShouldBe(1);
        resumed.DuplicateRows.ShouldBe(0);
        resumed.TotalRows.ShouldBe(451);
        (await fixture.Database.ScalarAsync<long>($"SELECT count(*) FROM customers WHERE source_import_job_id = '{job.Id}'")).ShouldBe(450);
        (await fixture.Database.ScalarAsync<long>($"SELECT count(*) FROM import_row_errors WHERE import_job_id = '{job.Id}'")).ShouldBe(1);
    }

    [Fact]
    public async Task Job_without_its_file_ends_at_once_with_a_reason_and_keeps_its_estimate()
    {
        await using var harness = new ProcessingHarness(fixture.Database, batchSize: 100);
        var job = await JobSeed.JobAsync(fixture.Database);

        await harness.Processor(harness.Writer).ProcessAsync(job, CancellationToken.None);

        var finished = await harness.LoadAsync(job.Id);
        finished.Status.ShouldBe(ImportStatus.Failed);
        finished.TotalRows.ShouldBe(10);
        finished.FailureReason.ShouldBe(CustomerImport.Application.Imports.ImportFailureReasons.FileUnreadable);
        finished.CompletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Reset_only_touches_processing_jobs()
    {
        await using var harness = new ProcessingHarness(fixture.Database, batchSize: 100);
        var processing = await JobSeed.JobAsync(fixture.Database);
        var completed = await JobSeed.JobAsync(fixture.Database, ImportStatus.Completed);

        var reset = await harness.Queue.ResetInterruptedAsync(CancellationToken.None);

        reset.ShouldBeGreaterThanOrEqualTo(1);
        (await harness.LoadAsync(processing.Id)).Status.ShouldBe(ImportStatus.Pending);
        (await harness.LoadAsync(completed.Id)).Status.ShouldBe(ImportStatus.Completed);
    }
}
