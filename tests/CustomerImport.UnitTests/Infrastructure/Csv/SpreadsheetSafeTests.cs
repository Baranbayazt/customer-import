using CustomerImport.Infrastructure.Csv;

namespace CustomerImport.UnitTests.Infrastructure.Csv;

// Same protection as eczanem's escapeFormula: a cell must never be evaluated as a formula in Excel.
public class SpreadsheetSafeTests
{
    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")", "'=HYPERLINK(\"http://x\")")]
    [InlineData("+90 532", "'+90 532")]
    [InlineData("-5", "'-5")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\tcmd", "'\tcmd")]
    [InlineData("\rcmd", "'\rcmd")]
    public void Formula_triggers_are_neutralised(string value, string expected)
    {
        SpreadsheetSafe.Escape(value).ShouldBe(expected);
    }

    [Theory]
    [InlineData("Ayşe")]
    [InlineData("C-0001,x")]
    [InlineData("")]
    [InlineData("a=b")]
    public void Other_values_are_unchanged(string value)
    {
        SpreadsheetSafe.Escape(value).ShouldBe(value);
    }
}
