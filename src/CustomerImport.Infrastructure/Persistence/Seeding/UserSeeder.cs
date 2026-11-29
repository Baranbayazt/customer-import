using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Persistence.Seeding;

/// <summary>Creates the operator and admin accounts when they are missing; never touches existing ones.</summary>
public sealed class UserSeeder(AppDbContext db, IPasswordHasher hasher, IOptions<SeedOptions> options, TimeProvider clock)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var seed = options.Value;
        await AddIfMissingAsync("operator", seed.OperatorPassword, UserRole.Operator, cancellationToken);
        await AddIfMissingAsync("admin", seed.AdminPassword, UserRole.Admin, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task AddIfMissingAsync(string username, string password, UserRole role, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Username == username, cancellationToken))
        {
            db.Users.Add(User.Create(username, hasher.Hash(password), role, clock.GetUtcNow()));
        }
    }
}
