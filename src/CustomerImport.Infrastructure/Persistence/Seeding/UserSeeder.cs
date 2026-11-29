using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Persistence.Seeding;

/// <summary>
/// Creates the demo accounts when they are missing; never touches existing ones. Two operators show
/// that users cannot see each other's uploads; the admin sees all of them.
/// </summary>
public sealed class UserSeeder(AppDbContext db, IPasswordHasher hasher, IOptions<SeedOptions> options, TimeProvider clock)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var seed = options.Value;
        await InsertIfMissingAsync(User.Create("admin", hasher.Hash(seed.AdminPassword), UserRole.Admin, clock.GetUtcNow()), cancellationToken);
        await InsertIfMissingAsync(User.Create("user1", hasher.Hash(seed.User1Password), UserRole.Operator, clock.GetUtcNow()), cancellationToken);
        await InsertIfMissingAsync(User.Create("user2", hasher.Hash(seed.User2Password), UserRole.Operator, clock.GetUtcNow()), cancellationToken);
    }

    // ON CONFLICT instead of check-then-insert: two instances starting together cannot both insert.
    private Task InsertIfMissingAsync(User user, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO users (id, username, password_hash, role, created_date, modified_date, is_active)
            VALUES ({user.Id}, {user.Username}, {user.PasswordHash}, {user.Role.ToString()}, {user.CreatedDate}, {user.ModifiedDate}, {user.IsActive})
            ON CONFLICT (username) DO NOTHING
            """, cancellationToken);
}
