using CustomerImport.Domain.Users;

namespace CustomerImport.Domain.Interfaces;

public interface IUserRepository
{
    Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken);

    /// <summary>The stored role of an active user; null when the user is missing or deactivated.</summary>
    Task<UserRole?> FindActiveRoleAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Usernames by id in one query; ids with no user are left out.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetUsernamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
