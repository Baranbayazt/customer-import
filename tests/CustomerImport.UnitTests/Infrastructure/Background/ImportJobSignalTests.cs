using CustomerImport.Infrastructure.Background;
using Microsoft.Extensions.Time.Testing;

namespace CustomerImport.UnitTests.Infrastructure.Background;

public class ImportJobSignalTests
{
    [Fact]
    public async Task Notify_releases_a_waiter_immediately()
    {
        var sut = new ImportJobSignal(new FakeTimeProvider(), capacity: 2);

        sut.Notify();

        (await sut.WaitAsync(TimeSpan.FromHours(1), CancellationToken.None)).ShouldBeTrue();
    }

    [Fact]
    public async Task Wait_ends_when_the_poll_interval_elapses()
    {
        var clock = new FakeTimeProvider();
        var sut = new ImportJobSignal(clock, capacity: 1);

        var wait = sut.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        wait.IsCompleted.ShouldBeFalse();
        clock.Advance(TimeSpan.FromSeconds(5));

        (await wait).ShouldBeFalse();
    }

    [Fact]
    public async Task Extra_notifications_beyond_capacity_are_dropped_silently()
    {
        var sut = new ImportJobSignal(new FakeTimeProvider(), capacity: 1);

        sut.Notify();
        sut.Notify();
        sut.Notify();

        (await sut.WaitAsync(TimeSpan.FromSeconds(1), CancellationToken.None)).ShouldBeTrue();
    }

    [Fact]
    public async Task Cancellation_ends_the_wait()
    {
        var sut = new ImportJobSignal(new FakeTimeProvider(), capacity: 1);
        using var cts = new CancellationTokenSource();

        var wait = sut.WaitAsync(TimeSpan.FromHours(1), cts.Token);
        await cts.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => wait);
    }
}
