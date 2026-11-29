using CustomerImport.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Convenient for `docker compose up`; in production migrations would be a separate step.</summary>
    public bool MigrateOnStartup { get; init; } = true;
}

/// <summary>Runs before the host starts: applies migrations (if enabled) and seeds the two accounts.</summary>
public sealed class DatabaseInitializer(AppDbContext db, UserSeeder seeder, IOptions<DatabaseOptions> options)
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (options.Value.MigrateOnStartup)
        {
            await db.Database.MigrateAsync(cancellationToken);
        }

        await seeder.SeedAsync(cancellationToken);
    }
}
