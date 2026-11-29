using CustomerImport.Domain.Imports;

namespace CustomerImport.UnitTests.Domain.Imports;

public class ImportOutcomeTests
{
    [Theory]
    [InlineData(10, 10, ImportStatus.Completed)]
    [InlineData(10, 9, ImportStatus.PartiallyCompleted)]
    [InlineData(10, 1, ImportStatus.PartiallyCompleted)]
    [InlineData(10, 0, ImportStatus.Failed)]
    [InlineData(0, 0, ImportStatus.Failed)]
    public void Final_status_depends_only_on_how_many_rows_were_imported(int total, int success, ImportStatus expected)
    {
        ImportOutcome.Decide(total, success).ShouldBe(expected);
    }
}
