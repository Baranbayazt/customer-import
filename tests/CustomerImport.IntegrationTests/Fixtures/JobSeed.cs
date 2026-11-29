using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Users;

namespace CustomerImport.IntegrationTests.Fixtures;

/// <summary>Inserts users and jobs directly, for tests that drive infrastructure without the API.</summary>
public static class JobSeed
{
    public static async Task<Guid> UserAsync(TestDatabase db)
    {
        var user = User.Create("u-" + Guid.NewGuid().ToString("N")[..12], "hash", UserRole.Operator, DateTimeOffset.UtcNow);
        await using var context = db.CreateContext();
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user.Id;
    }

    public static async Task<ImportJob> JobAsync(TestDatabase db, ImportStatus status = ImportStatus.Processing, DateTimeOffset? createdAt = null, Guid? owner = null)
    {
        var job = ImportJob.Create(
            "IMP-T-" + Guid.NewGuid().ToString("N")[..10], "test.csv", Guid.NewGuid() + ".csv", 100, ',', 10,
            owner ?? await UserAsync(db), createdAt ?? DateTimeOffset.UtcNow);
        await using (var context = db.CreateContext())
        {
            context.ImportJobs.Add(job);
            await context.SaveChangesAsync();
        }

        await db.ExecuteAsync($"UPDATE import_jobs SET status = '{status}' WHERE id = '{job.Id}'");
        return job;
    }
}
