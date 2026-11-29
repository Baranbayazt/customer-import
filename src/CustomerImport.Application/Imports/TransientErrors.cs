using System.Data.Common;

namespace CustomerImport.Application.Imports;

public static class TransientErrors
{
    /// <summary>
    /// A dropped connection or timeout anywhere in the chain. EF Core wraps the provider's exception
    /// in an InvalidOperationException, so the inner exceptions are checked as well.
    /// </summary>
    public static bool IsTransient(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbException { IsTransient: true })
            {
                return true;
            }
        }

        return false;
    }
}
