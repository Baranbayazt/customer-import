using CustomerImport.Domain.Imports;

namespace CustomerImport.Domain.Interfaces;

public interface IImportJobRepository
{
    Task<long> NextReferenceSequenceAsync(CancellationToken cancellationToken);

    Task AddAsync(ImportJob job, CancellationToken cancellationToken);

    /// <param name="ownerId">Null for admins; otherwise only the owner's job is returned.</param>
    Task<ImportJob?> FindAsync(Guid id, Guid? ownerId, CancellationToken cancellationToken);
}
