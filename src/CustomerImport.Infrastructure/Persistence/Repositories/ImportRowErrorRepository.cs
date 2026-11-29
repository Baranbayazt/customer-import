using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomerImport.Infrastructure.Persistence.Repositories;

internal sealed class ImportRowErrorRepository(AppDbContext db) : IImportRowErrorRepository
{
    // WHERE import_job_id = @id AND row_number > @after ORDER BY row_number: served by the primary key,
    // so a page costs the same at row 900,000 as at row 1 (no OFFSET scan).
    public async Task<IReadOnlyList<ImportRowError>> ListPageAsync(Guid jobId, int afterRow, int take, ImportErrorType? type, CancellationToken cancellationToken) =>
        await Errors(jobId)
            .Where(e => e.RowNumber > afterRow && (type == null || e.ErrorType == type))
            .Take(take)
            .ToListAsync(cancellationToken);

    public IAsyncEnumerable<ImportRowError> StreamAsync(Guid jobId, CancellationToken cancellationToken) =>
        Errors(jobId).AsAsyncEnumerable();

    public async Task<IReadOnlyList<ErrorCodeCount>> CountByCodeAsync(Guid jobId, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<ErrorCodeCount>($"""
            SELECT code AS "Code", count(*)::int AS "Count"
            FROM import_row_errors, unnest(error_codes) AS code
            WHERE import_job_id = {jobId}
            GROUP BY code
            ORDER BY count(*) DESC, code
            """).ToListAsync(cancellationToken);

    private IQueryable<ImportRowError> Errors(Guid jobId) =>
        db.ImportRowErrors.AsNoTracking().Where(e => e.ImportJobId == jobId).OrderBy(e => e.RowNumber);
}
