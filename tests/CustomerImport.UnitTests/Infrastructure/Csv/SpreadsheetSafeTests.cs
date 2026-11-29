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
    [InlineData("\ncmd", "'\ncmd")]
    [InlineData("＝1+2", "'＝1+2")]
    [InlineData("＋90", "'＋90")]
    [InlineData("－5", "'－5")]
    [InlineData("＠SUM(A1)", "'＠SUM(A1)")]
    public void Formula_triggers_are_neutralised(string value, string expected)
    {
        SpreadsheetSafe.Escape(value).ShouldBe(expected);
    }

    [Theory]
    [InlineData("C-1;Ali;=HYPERLINK(\"x\")", "C-1;Ali;'=HYPERLINK(\"x\")")]
    [InlineData("C-1,Ali,+90 532", "C-1,Ali,'+90 532")]
    [InlineData("C-1\t@SUM(A1)", "C-1\t'@SUM(A1)")]
    [InlineData("=a;-b", "'=a;'-b")]
    [InlineData("C-1;＝1+2", "C-1;'＝1+2")]
    [InlineData("C1;\"=1+1\";x", "C1;\"'=1+1\";x")]
    [InlineData("C1,\"x\r\n=HYPERLINK(1)\",y", "C1,\"x\r\n'=HYPERLINK(1)\",y")]
    [InlineData("C1,\"x\n+cmd\",y", "C1,\"x\n'+cmd\",y")]
    [InlineData("C-0001,Ali-Veli,a@b.com", "C-0001,Ali-Veli,a@b.com")]
    public void Every_field_inside_a_raw_line_is_neutralised(string rawLine, string expected)
    {
        SpreadsheetSafe.EscapeEmbedded(rawLine).ShouldBe(expected);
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
