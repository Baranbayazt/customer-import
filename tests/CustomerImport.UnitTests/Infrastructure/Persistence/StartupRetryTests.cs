using System.Data.Common;
using CustomerImport.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace CustomerImport.UnitTests.Infrastructure.Persistence;

public class StartupRetryTests
{
    private sealed class DatabaseDown : DbException;

    [Fact]
    public async Task Database_errors_are_retried_until_the_database_answers()
    {
        var calls = 0;

        await StartupRetry.RunAsync(() => ++calls < 3 ? throw new DatabaseDown() : Task.CompletedTask,
            attempts: 5, delay: TimeSpan.Zero, TimeProvider.System, NullLogger.Instance, CancellationToken.None);

        calls.ShouldBe(3);
    }

    [Fact]
    public async Task Gives_up_after_the_last_attempt()
    {
        var calls = 0;

        await Should.ThrowAsync<DatabaseDown>(() => StartupRetry.RunAsync(() => { calls++; throw new DatabaseDown(); },
            attempts: 3, delay: TimeSpan.Zero, new FakeTimeProvider(), NullLogger.Instance, CancellationToken.None));

        calls.ShouldBe(3);
    }

    [Fact]
    public async Task Other_errors_are_not_retried()
    {
        var calls = 0;

        await Should.ThrowAsync<InvalidOperationException>(() => StartupRetry.RunAsync(() => { calls++; throw new InvalidOperationException(); },
            attempts: 3, delay: TimeSpan.Zero, TimeProvider.System, NullLogger.Instance, CancellationToken.None));

        calls.ShouldBe(1);
    }
}
