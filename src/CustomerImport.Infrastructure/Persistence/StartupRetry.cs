using System.Data.Common;
using Microsoft.Extensions.Logging;

namespace CustomerImport.Infrastructure.Persistence;

/// <summary>
/// The database may come up after the API (a container restart, a slow volume). Database errors at
/// startup are retried for a while instead of ending the process; anything else fails at once.
/// </summary>
public static partial class StartupRetry
{
    public static async Task RunAsync(Func<Task> action, int attempts, TimeSpan delay, TimeProvider clock, ILogger logger, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await action();
                return;
            }
            catch (DbException exception) when (attempt < attempts)
            {
                DatabaseNotReady(logger, exception, attempt, attempts);
                await Task.Delay(delay, clock, cancellationToken);
            }
        }
    }

    [LoggerMessage(1014, LogLevel.Warning, "Database not reachable at startup (attempt {Attempt} of {Attempts}); retrying")]
    private static partial void DatabaseNotReady(ILogger logger, Exception exception, int attempt, int attempts);
}
