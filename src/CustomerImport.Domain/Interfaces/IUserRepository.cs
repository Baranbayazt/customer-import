using CustomerImport.Domain.Users;

namespace CustomerImport.Domain.Interfaces;

public interface IUserRepository
{
    Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken);

    Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Usernames by id in one query; ids with no user are left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetUsernamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
