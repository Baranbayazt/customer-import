using CustomerImport.Application.Imports;
using CustomerImport.Domain.Validation;
using CustomerImport.Infrastructure.Bulk;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace CustomerImport.IntegrationTests.Bulk;

public class NpgsqlCustomerBulkWriterTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private readonly TestDatabase _db = fixture.Database;
    private NpgsqlDataSource _dataSource = null!;
    private NpgsqlCustomerBulkWriter _sut = null!;

    public Task InitializeAsync()
    {
        _dataSource = NpgsqlDataSource.Create(_db.ConnectionString);
        _sut = new NpgsqlCustomerBulkWriter(_dataSource, new FakeTimeProvider(Now));
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _dataSource.DisposeAsync();

    private static ValidCustomerRow Valid(int row, string nationalId) => new(row, $"raw {row}", new ValidCustomer(
        $"C{row}", "Ayşe", "Yılmaz", nationalId, $"u{row}@ornek.com", "+905321234567", new DateOnly(1990, 4, 12),
        new DateTimeOffset(2024, 1, 15, 6, 30, 0, TimeSpan.Zero)));

    private static InvalidCustomerRow Invalid(int row) =>
        new(row, $"bad {row}", [ImportErrorCodes.InvalidEmail, ImportErrorCodes.InvalidPhone], "E-posta adresi geçersiz. Telefon numarası geçersiz.");

    private Task<long> Count(string sql) => _db.ScalarAsync<long>(sql);

    [Fact]
    public async Task Batch_writes_customers_errors_counters_and_checkpoint_together()
    {
        var job = await JobSeed.JobAsync(_db);
        var a = CsvBuilder.NextNationalId();
        var b = CsvBuilder.NextNationalId();

        var result = await _sut.WriteBatchAsync(new ImportBatch(job.Id, [Valid(2, a), Valid(4, b)], [Invalid(3)], 4), CancellationToken.None);

        result.ShouldBe(new BatchResult(2, 1, 0));
        (await _db.ScalarAsync<string>($"SELECT concat_ws('|', processed_rows, success_rows, invalid_rows, duplicate_rows, last_committed_row) FROM import_jobs WHERE id = '{job.Id}'"))
            .ShouldBe("3|2|1|0|4");
        (await _db.ScalarAsync<string>($"""
            SELECT concat_ws('|', external_customer_id, national_id, birth_date::text, created_date AT TIME ZONE 'UTC',
                             modified_date = created_date, is_active, source_row_number)
            FROM customers WHERE national_id = '{a}'
            """)).ShouldBe($"C2|{a}|1990-04-12|2024-01-15 06:30:00|t|t|2");
        (await _db.ScalarAsync<string>($"""
            SELECT concat_ws('|', row_number, error_type, array_to_string(error_codes, ','), error_message, raw_line, is_active)
            FROM import_row_errors WHERE import_job_id = '{job.Id}'
            """)).ShouldBe("3|Validation|INVALID_EMAIL,INVALID_PHONE|E-posta adresi geçersiz. Telefon numarası geçersiz.|bad 3|t");
    }

    [Fact]
    public async Task First_occurrence_in_a_batch_wins_and_later_ones_are_in_file_duplicates()
    {
        var job = await JobSeed.JobAsync(_db);
        var id = CsvBuilder.NextNationalId();

        var result = await _sut.WriteBatchAsync(new ImportBatch(job.Id, [Valid(2, id), Valid(3, id), Valid(4, id)], [], 4), CancellationToken.None);

        result.ShouldBe(new BatchResult(1, 0, 2));
        (await Count($"SELECT source_row_number FROM customers WHERE national_id = '{id}'")).ShouldBe(2);
        (await _db.ScalarAsync<string>($"SELECT string_agg(row_number || ':' || error_codes[1], ',' ORDER BY row_number) FROM import_row_errors WHERE import_job_id = '{job.Id}'"))
            .ShouldBe("3:DUPLICATE_NATIONAL_ID_IN_FILE,4:DUPLICATE_NATIONAL_ID_IN_FILE");
    }

    [Fact]
    public async Task Duplicate_of_an_earlier_batch_of_the_same_job_is_in_file()
    {
        var job = await JobSeed.JobAsync(_db);
        var id = CsvBuilder.NextNationalId();

        await _sut.WriteBatchAsync(new ImportBatch(job.Id, [Valid(2, id)], [], 2), CancellationToken.None);
        var second = await _sut.WriteBatchAsync(new ImportBatch(job.Id, [Valid(3, id)], [], 3), CancellationToken.None);

        second.ShouldBe(new BatchResult(0, 0, 1));
        (await _db.ScalarAsync<string>($"SELECT error_codes[1] FROM import_row_errors WHERE import_job_id = '{job.Id}' AND row_number = 3"))
            .ShouldBe("DUPLICATE_NATIONAL_ID_IN_FILE");
    }

    [Fact]
    public async Task Customer_from_another_job_is_an_existing_duplicate_and_stays_unchanged()
    {
        var first = await JobSeed.JobAsync(_db);
        var second = await JobSeed.JobAsync(_db);
        var id = CsvBuilder.NextNationalId();
        await _sut.WriteBatchAsync(new ImportBatch(first.Id, [Valid(2, id)], [], 2), CancellationToken.None);

        var result = await _sut.WriteBatchAsync(new ImportBatch(second.Id, [Valid(9, id) with { Customer = Valid(9, id).Customer with { FirstName = "Başka" } }], [], 9), CancellationToken.None);

        result.ShouldBe(new BatchResult(0, 0, 1));
        (await _db.ScalarAsync<string>($"SELECT first_name || '|' || source_import_job_id FROM customers WHERE national_id = '{id}'"))
            .ShouldBe($"Ayşe|{first.Id}");
        (await _db.ScalarAsync<string>($"SELECT error_codes[1] || '|' || error_message FROM import_row_errors WHERE import_job_id = '{second.Id}'"))
            .ShouldBe("DUPLICATE_NATIONAL_ID_EXISTING|T.C. kimlik numarası sistemde zaten kayıtlı.");
    }

    [Fact]
    public async Task Failure_inside_the_transaction_rolls_back_everything()
    {
        var job = await JobSeed.JobAsync(_db);
        var id = CsvBuilder.NextNationalId();
        // A test-only trigger makes the final counter update fail, i.e. after customers and errors were written.
        await _db.ExecuteAsync($"""
            CREATE OR REPLACE FUNCTION fail_checkpoint() RETURNS trigger AS $$
            BEGIN IF NEW.id = '{job.Id}' THEN RAISE EXCEPTION 'simulated crash'; END IF; RETURN NEW; END $$ LANGUAGE plpgsql;
            CREATE TRIGGER fail_checkpoint BEFORE UPDATE ON import_jobs FOR EACH ROW EXECUTE FUNCTION fail_checkpoint();
            """);
        try
        {
            await Should.ThrowAsync<PostgresException>(() =>
                _sut.WriteBatchAsync(new ImportBatch(job.Id, [Valid(2, id)], [Invalid(3)], 3), CancellationToken.None));
        }
        finally
        {
            await _db.ExecuteAsync("DROP TRIGGER fail_checkpoint ON import_jobs; DROP FUNCTION fail_checkpoint();");
        }

        (await Count($"SELECT count(*) FROM customers WHERE national_id = '{id}'")).ShouldBe(0);
        (await Count($"SELECT count(*) FROM import_row_errors WHERE import_job_id = '{job.Id}'")).ShouldBe(0);
        (await Count($"SELECT processed_rows + last_committed_row FROM import_jobs WHERE id = '{job.Id}'")).ShouldBe(0);
    }

    [Fact]
    public async Task Job_that_is_not_processing_cannot_be_written()
    {
        var job = await JobSeed.JobAsync(_db, CustomerImport.Domain.Imports.ImportStatus.Completed);
        var id = CsvBuilder.NextNationalId();

        await Should.ThrowAsync<InvalidOperationException>(() =>
            _sut.WriteBatchAsync(new ImportBatch(job.Id, [Valid(2, id)], [], 2), CancellationToken.None));

        (await Count($"SELECT count(*) FROM customers WHERE national_id = '{id}'")).ShouldBe(0);
    }

    [Fact]
    public async Task Consecutive_batches_on_one_pooled_connection_work()
    {
        var job = await JobSeed.JobAsync(_db);

        for (var i = 0; i < 3; i++)
        {
            await _sut.WriteBatchAsync(new ImportBatch(job.Id, [Valid(i + 2, CsvBuilder.NextNationalId())], [], i + 2), CancellationToken.None);
        }

        (await Count($"SELECT success_rows FROM import_jobs WHERE id = '{job.Id}'")).ShouldBe(3);
    }
}
