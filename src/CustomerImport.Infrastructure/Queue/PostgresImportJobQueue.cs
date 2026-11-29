using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Imports;
using Npgsql;

namespace CustomerImport.Infrastructure.Queue;

/// <summary>The job table is the queue, so a recorded job and its queue entry can never disagree.</summary>
public sealed class PostgresImportJobQueue(NpgsqlDataSource dataSource, TimeProvider clock) : IImportJobQueue
{
    // SKIP LOCKED: a row another worker is claiming is skipped instead of waited for, so two workers
    // never get the same job and never block each other.
    private const string ClaimSql = """
        UPDATE import_jobs
        SET status = 'Processing', started_at = COALESCE(started_at, @now), modified_date = @now
        WHERE id = (
            SELECT id FROM import_jobs
            WHERE status = 'Pending'
            ORDER BY created_date, id
            FOR UPDATE SKIP LOCKED
            LIMIT 1)
        RETURNING id
        """;

    private const string CompleteSql = """
        UPDATE import_jobs
        SET status = @status, total_rows = COALESCE(@total_rows, total_rows), failure_reason = @failure_reason,
            completed_at = @now, modified_date = @now
        WHERE id = @id AND status = 'Processing'
        """;

    private const string ReleaseSql = """
        UPDATE import_jobs SET status = 'Pending', modified_date = @now WHERE id = @id AND status = 'Processing'
        """;

    private const string ResetSql = """
        UPDATE import_jobs SET status = 'Pending', modified_date = @now WHERE status = 'Processing'
        """;

    public async Task<Guid?> ClaimNextAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(ClaimSql);
        command.Parameters.AddWithValue("now", clock.GetUtcNow());
        return await command.ExecuteScalarAsync(cancellationToken) as Guid?;
    }

    public async Task CompleteAsync(Guid jobId, ImportStatus status, int? actualTotalRows, string? failureReason, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(CompleteSql);
        command.Parameters.AddWithValue("id", jobId);
        command.Parameters.AddWithValue("status", status.ToString());
        command.Parameters.Add(new NpgsqlParameter<int?>("total_rows", actualTotalRows) { NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Integer });
        command.Parameters.Add(new NpgsqlParameter<string?>("failure_reason", failureReason) { NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Text });
        command.Parameters.AddWithValue("now", clock.GetUtcNow());
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task ReleaseAsync(Guid jobId, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(ReleaseSql);
        command.Parameters.AddWithValue("id", jobId);
        command.Parameters.AddWithValue("now", clock.GetUtcNow());
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<int> ResetInterruptedAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(ResetSql);
        command.Parameters.AddWithValue("now", clock.GetUtcNow());
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
