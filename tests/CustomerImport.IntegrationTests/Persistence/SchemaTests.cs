using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Persistence;

/// <summary>Checks the migrated schema against data-model.md (T012).</summary>
public class SchemaTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private readonly TestDatabase _db = fixture.Database;

    [Fact]
    public async Task National_id_is_the_only_unique_key_on_customers()
    {
        var uniqueIndexes = await _db.ScalarAsync<string>("""
            SELECT string_agg(indexdef, ' | ' ORDER BY indexname) FROM pg_indexes
            WHERE tablename = 'customers' AND indexdef LIKE 'CREATE UNIQUE%'
            """);

        uniqueIndexes.ShouldContain("(national_id)");
        uniqueIndexes.ShouldContain("(id)");
        uniqueIndexes.Split(" | ").Length.ShouldBe(2);
    }

    [Fact]
    public async Task Counter_invariant_is_enforced_by_a_check_constraint()
    {
        var definition = await _db.ScalarAsync<string>("""
            SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'ck_import_jobs_counters'
            """);

        definition.ShouldContain("processed_rows = ((success_rows + invalid_rows) + duplicate_rows)");
    }

    [Fact]
    public async Task Pending_queue_index_is_partial_and_history_index_is_per_uploader()
    {
        var pending = await _db.ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_import_jobs_pending'");
        var uploader = await _db.ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_import_jobs_uploader'");

        pending.ShouldContain("WHERE (status = 'Pending'::text)");
        uploader.ShouldContain("(uploaded_by, created_date DESC)");
    }

    [Fact]
    public async Task Only_start_end_and_failure_reason_are_nullable_on_import_jobs()
    {
        var nullable = await _db.ScalarAsync<string>("""
            SELECT string_agg(column_name, ',' ORDER BY column_name) FROM information_schema.columns
            WHERE table_name = 'import_jobs' AND is_nullable = 'YES'
            """);

        nullable.ShouldBe("completed_at,failure_reason,started_at");
    }

    [Fact]
    public async Task Customers_have_no_nullable_columns()
    {
        var count = await _db.ScalarAsync<long>("""
            SELECT count(*) FROM information_schema.columns WHERE table_name = 'customers' AND is_nullable = 'YES'
            """);

        count.ShouldBe(0);
    }

    [Theory]
    [InlineData("users")]
    [InlineData("import_jobs")]
    [InlineData("customers")]
    [InlineData("import_row_errors")]
    public async Task Every_table_has_not_null_audit_columns(string table)
    {
        var columns = await _db.ScalarAsync<string>($"""
            SELECT string_agg(column_name || ':' || data_type, ',' ORDER BY column_name) FROM information_schema.columns
            WHERE table_name = '{table}' AND column_name IN ('created_date','modified_date','is_active') AND is_nullable = 'NO'
            """);

        columns.ShouldBe("created_date:timestamp with time zone,is_active:boolean,modified_date:timestamp with time zone");
    }

    [Fact]
    public async Task Import_row_errors_are_keyed_by_job_and_row_number()
    {
        var pk = await _db.ScalarAsync<string>("""
            SELECT pg_get_constraintdef(oid) FROM pg_constraint
            WHERE conrelid = 'import_row_errors'::regclass AND contype = 'p'
            """);

        pk.ShouldBe("PRIMARY KEY (import_job_id, row_number)");
    }

    [Fact]
    public async Task No_column_has_a_database_default()
    {
        // The application writes every column; identity columns are not column defaults.
        var count = await _db.ScalarAsync<long>("""
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema = 'public' AND column_default IS NOT NULL AND table_name <> '__EFMigrationsHistory'
            """);

        count.ShouldBe(0);
    }

    [Fact]
    public async Task Reference_number_sequence_exists()
    {
        var next = await _db.ScalarAsync<long>("SELECT nextval('import_reference_seq')");

        next.ShouldBeGreaterThan(0);
    }
}
