using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomerImport.Infrastructure.Persistence.Repositories;

internal sealed class ImportJobRepository(AppDbContext db) : IImportJobRepository
{
    public Task<long> NextReferenceSequenceAsync(CancellationToken cancellationToken) =>
        db.Database.SqlQuery<long>($"SELECT nextval('import_reference_seq') AS \"Value\"").SingleAsync(cancellationToken);

    public async Task AddAsync(ImportJob job, CancellationToken cancellationToken)
    {
        db.ImportJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<ImportJob?> FindAsync(Guid id, Guid? ownerId, CancellationToken cancellationToken) =>
        db.ImportJobs.AsNoTracking()
            .Where(j => j.Id == id && (ownerId == null || j.UploadedBy == ownerId))
            .SingleOrDefaultAsync(cancellationToken);

    // Operators see their own rows through ix_import_jobs_uploader (uploaded_by, created_date DESC).
    public async Task<PagedResult<ImportJob>> ListAsync(ImportJobFilter filter, CancellationToken cancellationToken)
    {
        var query = db.ImportJobs.AsNoTracking();
        if (filter.OwnerId is { } owner)
        {
            query = query.Where(j => j.UploadedBy == owner);
        }

        if (filter.Status is { } status)
        {
            query = query.Where(j => j.Status == status);
        }

        // Npgsql writes timestamptz parameters only with offset 0; a client in Türkiye sends +03:00.
        if (filter.From?.ToUniversalTime() is { } from)
        {
            query = query.Where(j => j.CreatedDate >= from);
        }

        if (filter.To?.ToUniversalTime() is { } to)
        {
            query = query.Where(j => j.CreatedDate <= to);
        }

        var total = await query.CountAsync(cancellationToken);
        var ordered = filter.Descending
            ? query.OrderByDescending(j => j.CreatedDate).ThenByDescending(j => j.Id)
            : query.OrderBy(j => j.CreatedDate).ThenBy(j => j.Id);
        var items = await ordered.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(cancellationToken);

        return new PagedResult<ImportJob>(items, total);
    }
}
