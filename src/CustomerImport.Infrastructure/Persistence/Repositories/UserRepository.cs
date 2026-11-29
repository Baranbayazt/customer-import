using CustomerImport.Domain.Interfaces;
using CustomerImport.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CustomerImport.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> FindByUsernameAsync(string username, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Username == username, cancellationToken);

    public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Id == id && u.IsActive, cancellationToken);
}
