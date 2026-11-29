using CustomerImport.Domain.Imports;

namespace CustomerImport.Domain.Interfaces;

public sealed record ImportJobFilter(Guid? OwnerId, ImportStatus? Status, DateTimeOffset? From, DateTimeOffset? To, bool Descending, int Page, int PageSize);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalItems);

public interface IImportJobRepository
{
    Task<long> NextReferenceSequenceAsync(CancellationToken cancellationToken);

    Task AddAsync(ImportJob job, CancellationToken cancellationToken);

    /// <param name="ownerId">Null for admins; otherwise only the owner's job is returned.</param>
    Task<ImportJob?> FindAsync(Guid id, Guid? ownerId, CancellationToken cancellationToken);

    Task<PagedResult<ImportJob>> ListAsync(ImportJobFilter filter, CancellationToken cancellationToken);
}
