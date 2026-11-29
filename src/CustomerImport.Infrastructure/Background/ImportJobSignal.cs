using System.Threading.Channels;
using CustomerImport.Application.Abstractions;

namespace CustomerImport.Infrastructure.Background;

/// <summary>
/// In-process wake-up call for idle workers. Losing a notification is harmless: workers also poll,
/// and the database, not this channel, is the source of truth for pending jobs.
/// </summary>
public sealed class ImportJobSignal(TimeProvider clock, int capacity) : IImportJobSignal
{
    private readonly Channel<byte> _channel = Channel.CreateBounded<byte>(
        new BoundedChannelOptions(capacity) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Notify() => _channel.Writer.TryWrite(0);

    /// <returns>True when woken by a notification, false when the poll interval elapsed.</returns>
    public async Task<bool> WaitAsync(TimeSpan pollInterval, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(pollInterval, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        try
        {
            await _channel.Reader.WaitToReadAsync(linked.Token);
            return _channel.Reader.TryRead(out _);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
