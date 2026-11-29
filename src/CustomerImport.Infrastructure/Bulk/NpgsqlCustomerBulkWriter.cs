using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Imports;
using CustomerImport.Domain.Validation;
using Npgsql;
using NpgsqlTypes;

namespace CustomerImport.Infrastructure.Bulk;

/// <summary>
/// One batch = one transaction: binary COPY into a session-local staging table, a set-based merge
/// into customers, duplicate classification, error rows and the counter/checkpoint update.
/// customers cannot be COPY targets directly: a single unique violation would abort the whole COPY.
/// </summary>
public sealed class NpgsqlCustomerBulkWriter(NpgsqlDataSource dataSource, TimeProvider clock) : ICustomerBulkWriter
{
    // Created per batch: returning a connection to the pool runs DISCARD ALL, which drops temp tables.
    private const string CreateStagingSql = """
        CREATE TEMP TABLE IF NOT EXISTS stg (
            row_number integer PRIMARY KEY,
            external_customer_id text NOT NULL,
            first_name text NOT NULL,
            last_name text NOT NULL,
            national_id char(11) NOT NULL,
            email text NOT NULL,
            phone text NOT NULL,
            birth_date date NOT NULL,
            created_date timestamptz NOT NULL,
            raw_line text NOT NULL,
            inserted boolean NOT NULL DEFAULT false
        ) ON COMMIT DELETE ROWS
        """;

    private const string CopyStagingSql = """
        COPY stg (row_number, external_customer_id, first_name, last_name, national_id, email, phone, birth_date, created_date, raw_line)
        FROM STDIN (FORMAT BINARY)
        """;

    private const string CopyErrorsSql = """
        COPY import_row_errors (import_job_id, row_number, error_type, error_codes, error_message, raw_line, created_date, modified_date, is_active)
        FROM STDIN (FORMAT BINARY)
        """;

    // Rows are inserted in national_id order, so every concurrent writer takes the unique-index locks
    // in the same order and two overlapping files cannot deadlock (ConcurrentFilesTests). DISTINCT ON
    // keeps the first occurrence in the file for each national_id. ON CONFLICT skips customers that
    // already exist; RETURNING tells us exactly which rows made it in.
    private const string MergeSql = """
        WITH ins AS (
            INSERT INTO customers (external_customer_id, first_name, last_name, national_id, email, phone, birth_date,
                                   source_import_job_id, source_row_number, created_date, modified_date, is_active)
            SELECT DISTINCT ON (national_id)
                   external_customer_id, first_name, last_name, national_id, email, phone, birth_date,
                   @job_id, row_number, created_date, created_date, true
            FROM stg
            ORDER BY national_id, row_number
            ON CONFLICT (national_id) DO NOTHING
            RETURNING source_row_number)
        UPDATE stg SET inserted = true FROM ins WHERE stg.row_number = ins.source_row_number
        """;

    // A separate statement after the merge, so it also sees rows committed meanwhile by other jobs.
    private const string ClassifyDuplicatesSql = """
        INSERT INTO import_row_errors (import_job_id, row_number, error_type, error_codes, error_message, raw_line,
                                       created_date, modified_date, is_active)
        SELECT @job_id, s.row_number, 'Duplicate',
               ARRAY[CASE WHEN c.source_import_job_id = @job_id THEN @code_in_file ELSE @code_existing END],
               CASE WHEN c.source_import_job_id = @job_id THEN @message_in_file ELSE @message_existing END,
               s.raw_line, @now, @now, true
        FROM stg s
        JOIN customers c ON c.national_id = s.national_id
        WHERE NOT s.inserted
        """;

    private const string UpdateCountersSql = """
        UPDATE import_jobs
        SET processed_rows = processed_rows + @inserted + @invalid + @duplicate,
            success_rows = success_rows + @inserted,
            invalid_rows = invalid_rows + @invalid,
            duplicate_rows = duplicate_rows + @duplicate,
            last_committed_row = @last_row,
            modified_date = @now
        WHERE id = @job_id AND status = 'Processing'
        """;

    public async Task<BatchResult> WriteBatchAsync(ImportBatch batch, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await ExecuteAsync(connection, CreateStagingSql, cancellationToken);
        await CopyStagingAsync(connection, batch.ValidRows, cancellationToken);
        await CopyErrorsAsync(connection, batch, now, cancellationToken);

        var inserted = await ExecuteAsync(connection, MergeSql, cancellationToken, ("job_id", batch.JobId));
        var duplicate = await ExecuteAsync(connection, ClassifyDuplicatesSql, cancellationToken,
            ("job_id", batch.JobId), ("now", now),
            ("code_in_file", ImportErrorCodes.DuplicateNationalIdInFile),
            ("code_existing", ImportErrorCodes.DuplicateNationalIdExisting),
            ("message_in_file", ImportErrorCodes.Message(ImportErrorCodes.DuplicateNationalIdInFile)),
            ("message_existing", ImportErrorCodes.Message(ImportErrorCodes.DuplicateNationalIdExisting)));

        if (inserted + duplicate != batch.ValidRows.Count)
        {
            throw new InvalidOperationException("Every valid row must end up either imported or classified as duplicate.");
        }

        var updated = await ExecuteAsync(connection, UpdateCountersSql, cancellationToken,
            ("job_id", batch.JobId), ("inserted", inserted), ("invalid", batch.InvalidRows.Count),
            ("duplicate", duplicate), ("last_row", batch.LastRowNumber), ("now", now));
        if (updated == 0)
        {
            throw new InvalidOperationException($"Import job {batch.JobId} is not in Processing state.");
        }

        // Commit is not cancellable: the outcome is either fully committed or (before this line) fully rolled back.
        await transaction.CommitAsync(CancellationToken.None);
        return new BatchResult(inserted, batch.InvalidRows.Count, duplicate);
    }

    private static async Task CopyStagingAsync(NpgsqlConnection connection, IReadOnlyList<ValidCustomerRow> rows, CancellationToken cancellationToken)
    {
        await using var importer = await connection.BeginBinaryImportAsync(CopyStagingSql, cancellationToken);
        foreach (var row in rows)
        {
            var c = row.Customer;
            await importer.StartRowAsync(cancellationToken);
            await importer.WriteAsync(row.RowNumber, NpgsqlDbType.Integer, cancellationToken);
            await importer.WriteAsync(c.CustomerId, NpgsqlDbType.Text, cancellationToken);
            await importer.WriteAsync(c.FirstName, NpgsqlDbType.Text, cancellationToken);
            await importer.WriteAsync(c.LastName, NpgsqlDbType.Text, cancellationToken);
            await importer.WriteAsync(c.NationalId, NpgsqlDbType.Char, cancellationToken);
            await importer.WriteAsync(c.Email, NpgsqlDbType.Text, cancellationToken);
            await importer.WriteAsync(c.Phone, NpgsqlDbType.Text, cancellationToken);
            await importer.WriteAsync(c.BirthDate, NpgsqlDbType.Date, cancellationToken);
            await importer.WriteAsync(c.CreatedDate, NpgsqlDbType.TimestampTz, cancellationToken);
            await importer.WriteAsync(row.RawLine, NpgsqlDbType.Text, cancellationToken);
        }

        await importer.CompleteAsync(cancellationToken);
    }

    private static async Task CopyErrorsAsync(NpgsqlConnection connection, ImportBatch batch, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (batch.InvalidRows.Count == 0)
        {
            return;
        }

        await using var importer = await connection.BeginBinaryImportAsync(CopyErrorsSql, cancellationToken);
        foreach (var row in batch.InvalidRows)
        {
            await importer.StartRowAsync(cancellationToken);
            await importer.WriteAsync(batch.JobId, NpgsqlDbType.Uuid, cancellationToken);
            await importer.WriteAsync(row.RowNumber, NpgsqlDbType.Integer, cancellationToken);
            await importer.WriteAsync("Validation", NpgsqlDbType.Text, cancellationToken);
            await importer.WriteAsync(row.ErrorCodes.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Text, cancellationToken);
            await importer.WriteAsync(row.ErrorMessage, NpgsqlDbType.Text, cancellationToken);
            await importer.WriteAsync(row.RawLine, NpgsqlDbType.Text, cancellationToken);
            await importer.WriteAsync(now, NpgsqlDbType.TimestampTz, cancellationToken);
            await importer.WriteAsync(now, NpgsqlDbType.TimestampTz, cancellationToken);
            await importer.WriteAsync(true, NpgsqlDbType.Boolean, cancellationToken);
        }

        await importer.CompleteAsync(cancellationToken);
    }

    private static async Task<int> ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
