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

    [Fact]
    public async Task Usernames_are_looked_up_in_one_go_and_unknown_ids_are_left_out()
    {
        var now = DateTimeOffset.UtcNow;
        var first = User.Create("lookup-first", "hash", UserRole.Operator, now);
        var second = User.Create("lookup-second", "hash", UserRole.Admin, now);
        await using (var db = fixture.Database.CreateContext())
        {
            db.Users.AddRange(first, second);
            await db.SaveChangesAsync();
        }

        await using var context = fixture.Database.CreateContext();
        var names = await new UserRepository(context).GetUsernamesAsync([first.Id, second.Id, Guid.NewGuid()], CancellationToken.None);

        names.Count.ShouldBe(2);
        names[first.Id].ShouldBe("lookup-first");
        names[second.Id].ShouldBe("lookup-second");
    }
}
