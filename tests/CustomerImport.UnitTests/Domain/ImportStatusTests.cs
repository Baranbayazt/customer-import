using CustomerImport.Domain.Imports;

namespace CustomerImport.UnitTests.Domain;

public class ImportStatusTests
{
    [Theory]
    [InlineData(ImportStatus.Pending, false)]
    [InlineData(ImportStatus.Processing, false)]
    [InlineData(ImportStatus.Completed, true)]
    [InlineData(ImportStatus.PartiallyCompleted, true)]
    [InlineData(ImportStatus.Failed, true)]
    public void Only_outcome_statuses_are_final(ImportStatus status, bool expected)
    {
        status.IsFinal().ShouldBe(expected);
    }
}
