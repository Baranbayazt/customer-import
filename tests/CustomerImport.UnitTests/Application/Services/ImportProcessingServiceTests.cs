using System.Runtime.CompilerServices;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Imports;
using CustomerImport.Application.Options;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Validation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CustomerImport.UnitTests.Application.Services;

public class ImportProcessingServiceTests
{
    private static readonly FakeTimeProvider Clock = new(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));

    private readonly IFileStorage _storage = Substitute.For<IFileStorage>();
    private readonly ICsvRowReader _reader = Substitute.For<ICsvRowReader>();
    private readonly ICustomerBulkWriter _writer = Substitute.For<ICustomerBulkWriter>();
    private readonly IImportJobQueue _queue = Substitute.For<IImportJobQueue>();
    private readonly List<ImportBatch> _batches = [];
    private readonly ImportProcessingService _sut;

    public ImportProcessingServiceTests()
    {
        _storage.OpenRead(Arg.Any<string>()).Returns(_ => new MemoryStream());
        _storage.GetSize(Arg.Any<string>()).Returns(100L); // same as Job()
        _writer.WriteBatchAsync(Arg.Any<ImportBatch>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var batch = call.Arg<ImportBatch>();
            _batches.Add(batch);
            return new BatchResult(batch.ValidRows.Count, batch.InvalidRows.Count, 0);
        });
        _sut = Create(batchSize: 2);
    }

    private ImportProcessingService Create(int batchSize, long maxBatchBytes = 64L * 1024 * 1024) => new(
        _storage, _reader, new CustomerRowValidator(Clock), _writer, _queue,
        Microsoft.Extensions.Options.Options.Create(new ImportOptions { BatchSize = batchSize, MaxBatchBytes = maxBatchBytes }),
        NullLogger<ImportProcessingService>.Instance);

    private static ImportJob Job(int totalRows = 5) =>
        ImportJob.Create("IMP-1", "a.csv", "stored.csv", 100, ',', totalRows, Guid.NewGuid(), Clock.GetUtcNow());

    private static CsvRow ValidRow(int rowNumber) => new(rowNumber, $"line {rowNumber}", new CustomerFields(
        $"C{rowNumber}", "Ayşe", "Yılmaz", "10000000146", "a@b.com", "05321234567", "1990-04-12", "2024-01-15"));

    private static CsvRow InvalidRow(int rowNumber) => new(rowNumber, $"line {rowNumber}", new CustomerFields(
        $"C{rowNumber}", "", "Yılmaz", "10000000147", "a@b.com", "05321234567", "1990-04-12", "2024-01-15"));

    private void Rows(params CsvRow[] rows) =>
        _reader.ReadAsync(Arg.Any<Stream>(), ',', Arg.Any<CancellationToken>()).Returns(_ => ToAsync(rows));

    private static async IAsyncEnumerable<CsvRow> ToAsync(IEnumerable<CsvRow> rows, [EnumeratorCancellation] CancellationToken ct = default)
    {
        foreach (var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return row;
        }
    }

    [Fact]
    public async Task Rows_are_written_in_batches_of_the_configured_size()
    {
        Rows(ValidRow(2), ValidRow(3), ValidRow(4), ValidRow(5), ValidRow(6));

        await _sut.ProcessAsync(Job(), CancellationToken.None);

        _batches.Select(b => b.ValidRows.Count).ShouldBe([2, 2, 1]);
        _batches.Select(b => b.LastRowNumber).ShouldBe([3, 5, 6]);
        await _queue.Received(1).CompleteAsync(Arg.Any<Guid>(), ImportStatus.Completed, 5, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Invalid_and_malformed_rows_go_to_the_error_list_with_all_codes()
    {
        Rows(ValidRow(2), InvalidRow(3), new CsvRow(4, "broken", null));

        await Create(batchSize: 10).ProcessAsync(Job(3), CancellationToken.None);

        var batch = _batches.ShouldHaveSingleItem();
        batch.ValidRows.Select(r => r.RowNumber).ShouldBe([2]);
        batch.InvalidRows.Select(r => r.RowNumber).ShouldBe([3, 4]);
        batch.InvalidRows[0].ErrorCodes.ShouldBe([ImportErrorCodes.RequiredFirstName, ImportErrorCodes.InvalidNationalIdChecksum]);
        batch.InvalidRows[0].ErrorMessage.ShouldBe("Ad zorunlu. T.C. kimlik numarasının kontrol haneleri hatalı.");
        batch.InvalidRows[1].ErrorCodes.ShouldBe([ImportErrorCodes.MalformedRow]);
        await _queue.Received(1).CompleteAsync(Arg.Any<Guid>(), ImportStatus.PartiallyCompleted, 3, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task No_imported_rows_finishes_as_failed_with_a_reason()
    {
        Rows(InvalidRow(2));

        await _sut.ProcessAsync(Job(1), CancellationToken.None);

        await _queue.Received(1).CompleteAsync(Arg.Any<Guid>(), ImportStatus.Failed, 1, ImportFailureReasons.NoRowsImported, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Total_rows_is_corrected_to_the_real_record_count()
    {
        Rows(ValidRow(2), ValidRow(4)); // upload counted 3 physical lines because of a quoted newline

        await _sut.ProcessAsync(Job(3), CancellationToken.None);

        await _queue.Received(1).CompleteAsync(Arg.Any<Guid>(), ImportStatus.Completed, 2, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resumed_job_skips_committed_rows_and_keeps_earlier_counters()
    {
        var job = Job(4);
        typeof(ImportJob).GetProperty(nameof(ImportJob.LastCommittedRow))!.SetValue(job, 3);
        typeof(ImportJob).GetProperty(nameof(ImportJob.ProcessedRows))!.SetValue(job, 2);
        typeof(ImportJob).GetProperty(nameof(ImportJob.SuccessRows))!.SetValue(job, 2);
        Rows(ValidRow(2), ValidRow(3), ValidRow(4), ValidRow(5));

        await _sut.ProcessAsync(job, CancellationToken.None);

        _batches.SelectMany(b => b.ValidRows).Select(r => r.RowNumber).ShouldBe([4, 5]);
        await _queue.Received(1).CompleteAsync(job.Id, ImportStatus.Completed, 4, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Missing_file_finishes_without_retry_and_keeps_the_estimated_total()
    {
        _storage.OpenRead(Arg.Any<string>()).Throws(new FileNotFoundException());

        await _sut.ProcessAsync(Job(5), CancellationToken.None);

        await _queue.Received(1).CompleteAsync(Arg.Any<Guid>(), ImportStatus.Failed, null, ImportFailureReasons.FileUnreadable, Arg.Any<CancellationToken>());
        await _writer.DidNotReceive().WriteBatchAsync(Arg.Any<ImportBatch>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unclosed_quote_ends_the_job_with_the_line_number_in_the_reason()
    {
        _reader.ReadAsync(Arg.Any<Stream>(), ',', Arg.Any<CancellationToken>()).Returns(_ => Failing());

        await Create(batchSize: 10).ProcessAsync(Job(5), CancellationToken.None);

        _batches.ShouldHaveSingleItem().ValidRows.Count.ShouldBe(1);
        await _queue.Received(1).CompleteAsync(Arg.Any<Guid>(), ImportStatus.PartiallyCompleted, null,
            Arg.Is<string>(r => r.Contains("3. satır", StringComparison.Ordinal)), Arg.Any<CancellationToken>());

        static async IAsyncEnumerable<CsvRow> Failing()
        {
            yield return ValidRow(2);
            await Task.Yield();
            throw new MalformedFileException(3);
        }
    }

    [Fact]
    public async Task Unexpected_failure_keeps_committed_work_and_records_a_reason()
    {
        Rows(ValidRow(2), ValidRow(3), ValidRow(4));
        var calls = 0;
        _writer.WriteBatchAsync(Arg.Any<ImportBatch>(), Arg.Any<CancellationToken>()).Returns(call =>
            ++calls == 1 ? new BatchResult(2, 0, 0) : throw new InvalidOperationException("boom"));

        await _sut.ProcessAsync(Job(3), CancellationToken.None);

        await _queue.Received(1).CompleteAsync(Arg.Any<Guid>(), ImportStatus.PartiallyCompleted, null, ImportFailureReasons.Unexpected, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transient_database_error_propagates_without_finishing_the_job()
    {
        Rows(ValidRow(2), ValidRow(3), ValidRow(4));
        var calls = 0;
        _writer.WriteBatchAsync(Arg.Any<ImportBatch>(), Arg.Any<CancellationToken>()).Returns(call =>
            ++calls == 1 ? new BatchResult(2, 0, 0) : throw new TransientDbException());

        await Should.ThrowAsync<TransientDbException>(() => _sut.ProcessAsync(Job(3), CancellationToken.None));

        await _queue.DidNotReceiveWithAnyArgs().CompleteAsync(default, default, default, default, default);
    }

    private sealed class TransientDbException : System.Data.Common.DbException
    {
        public override bool IsTransient => true;
    }

    [Fact]
    public async Task Cancellation_propagates_without_finishing_the_job()
    {
        Rows(ValidRow(2), ValidRow(3));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => _sut.ProcessAsync(Job(2), cts.Token));

        await _queue.DidNotReceiveWithAnyArgs().CompleteAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Failure_during_shutdown_leaves_the_job_for_resume_instead_of_ending_it()
    {
        Rows(ValidRow(2), ValidRow(3));
        using var cts = new CancellationTokenSource();
        _writer.WriteBatchAsync(Arg.Any<ImportBatch>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<BatchResult>(
            new InvalidOperationException("connection closed by shutdown")));
        _writer.When(w => w.WriteBatchAsync(Arg.Any<ImportBatch>(), Arg.Any<CancellationToken>())).Do(_ => cts.Cancel());

        await Should.ThrowAsync<InvalidOperationException>(() => _sut.ProcessAsync(Job(2), cts.Token));

        await _queue.DidNotReceiveWithAnyArgs().CompleteAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task Batch_is_also_cut_by_size_so_wide_rows_do_not_pile_up_in_memory()
    {
        var wide = new string('x', 600); // 1.2 KB as UTF-16
        Rows([.. Enumerable.Range(2, 4).Select(n => ValidRow(n) with { RawLine = wide })]);
        var sut = Create(batchSize: 100, maxBatchBytes: 2_048);

        await sut.ProcessAsync(Job(4), CancellationToken.None);

        _batches.Select(b => b.ValidRows.Count).ShouldBe([2, 2]);
    }

    [Fact]
    public async Task Stored_file_that_changed_size_since_upload_is_not_processed()
    {
        Rows(ValidRow(2));
        _storage.GetSize(Arg.Any<string>()).Returns(60L);

        await _sut.ProcessAsync(Job(1), CancellationToken.None);

        await _queue.Received(1).CompleteAsync(Arg.Any<Guid>(), ImportStatus.Failed, null, ImportFailureReasons.FileChanged, Arg.Any<CancellationToken>());
        _batches.ShouldBeEmpty();
    }
}
