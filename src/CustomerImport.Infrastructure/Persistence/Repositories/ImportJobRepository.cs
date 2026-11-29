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
}
