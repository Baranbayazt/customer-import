using CustomerImport.Domain.Users;
using CustomerImport.Infrastructure.Persistence.Repositories;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Persistence;

public class UserRepositoryTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task Is_active_reflects_the_stored_flag_and_missing_users_are_inactive()
    {
        var now = DateTimeOffset.UtcNow;
        var active = User.Create("active-user", "hash", UserRole.Operator, now);
        var inactive = User.Create("inactive-user", "hash", UserRole.Operator, now);
        inactive.Deactivate(now);
        await using (var db = fixture.Database.CreateContext())
        {
            db.Users.AddRange(active, inactive);
            await db.SaveChangesAsync();
        }

        await using var context = fixture.Database.CreateContext();
        var sut = new UserRepository(context);

        (await sut.IsActiveAsync(active.Id, CancellationToken.None)).ShouldBeTrue();
        (await sut.IsActiveAsync(inactive.Id, CancellationToken.None)).ShouldBeFalse();
        (await sut.IsActiveAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBeFalse();
        (await sut.FindByUsernameAsync("active-user", CancellationToken.None))!.Id.ShouldBe(active.Id);
    }
}
