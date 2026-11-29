using CustomerImport.Application.Contracts;
using CustomerImport.Application.Mapping;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Interfaces;

namespace CustomerImport.Application.Services;

public sealed class ImportQueryService(IImportJobRepository jobs)
{
    /// <summary>Someone else's job looks exactly like a missing one, so its existence does not leak.</summary>
    public async Task<ImportJobResponse> GetAsync(Guid id, UserContext user, CancellationToken cancellationToken)
    {
        var job = await jobs.FindAsync(id, user.OwnerFilter, cancellationToken) ?? throw new NotFoundException("İşlem bulunamadı.");
        return ImportJobMapper.ToResponse(job);
    }
}
