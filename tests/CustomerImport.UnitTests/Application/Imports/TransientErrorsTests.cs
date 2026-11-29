using System.Data.Common;
using CustomerImport.Application.Imports;

namespace CustomerImport.UnitTests.Application.Imports;

public class TransientErrorsTests
{
    private sealed class FakeDbException(bool transient) : DbException
    {
        public override bool IsTransient => transient;
    }

    [Fact]
    public void Transient_database_error_is_found_directly_or_wrapped()
    {
        TransientErrors.IsTransient(new FakeDbException(true)).ShouldBeTrue();
        TransientErrors.IsTransient(new InvalidOperationException("wrapped", new FakeDbException(true))).ShouldBeTrue();
    }

    [Fact]
    public void Other_errors_are_not_transient()
    {
        TransientErrors.IsTransient(new FakeDbException(false)).ShouldBeFalse();
        TransientErrors.IsTransient(new InvalidOperationException("boom")).ShouldBeFalse();
    }
}
