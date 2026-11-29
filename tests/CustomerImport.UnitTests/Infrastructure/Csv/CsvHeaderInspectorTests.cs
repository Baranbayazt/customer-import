using System.Globalization;
using System.Text;
using CustomerImport.Infrastructure.Csv;

namespace CustomerImport.UnitTests.Infrastructure.Csv;

public class CsvHeaderInspectorTests
{
    private const string Header = "Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date";
    private readonly CsvHeaderInspector _sut = new();

    private Task<CustomerImport.Application.Abstractions.HeaderInspection> Inspect(string content, bool bom = false)
    {
        var bytes = (bom ? Encoding.UTF8.GetPreamble() : []).Concat(Encoding.UTF8.GetBytes(content)).ToArray();
        return _sut.InspectAsync(new MemoryStream(bytes), CancellationToken.None);
    }

    [Theory]
    [InlineData(',')]
    [InlineData(';')]
    [InlineData('\t')]
    public async Task Detects_the_delimiter_from_the_header(char delimiter)
    {
        var result = await Inspect(Header.Replace(',', delimiter) + "\nx");

        result.Delimiter.ShouldBe(delimiter);
        result.MissingColumns.ShouldBeEmpty();
    }

    [Fact]
    public async Task Column_names_match_regardless_of_order_case_spaces_underscores_and_hyphens()
    {
        var result = await Inspect("created-date;BIRTH_DATE;phone;e mail;National ID;lastname;FirstName;customer_id\n");

        result.MissingColumns.ShouldBeEmpty();
        result.Delimiter.ShouldBe(';');
    }

    [Fact]
    public async Task Missing_columns_are_listed_with_their_documented_names()
    {
        var result = await Inspect("Customer ID,First Name,Last Name,Email,Phone,Created Date,Extra\n");

        result.MissingColumns.ShouldBe(["National ID", "Birth Date"]);
    }

    [Fact]
    public async Task Bom_is_ignored()
    {
        (await Inspect(Header + "\n", bom: true)).MissingColumns.ShouldBeEmpty();
    }

    [Fact]
    public async Task Quoted_header_cells_are_unquoted()
    {
        (await Inspect("\"Customer ID\",\"First Name\",\"Last Name\",\"National ID\",Email,Phone,\"Birth Date\",\"Created Date\"\n"))
            .MissingColumns.ShouldBeEmpty();
    }

    [Fact]
    public async Task Turkish_culture_does_not_break_matching()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            (await Inspect("customer id,first name,last name,national id,email,phone,birth date,created date\n"))
                .MissingColumns.ShouldBeEmpty();
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public async Task Empty_content_reports_every_column_missing()
    {
        (await Inspect("")).MissingColumns.Count.ShouldBe(8);
    }

    [Theory]
    [InlineData("Customer ID,First \"Name,Last Name,National ID,Email,Phone,Birth Date,Created Date\nx")]
    [InlineData("Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date\"\nx")]
    [InlineData("\"Customer ID\"x,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date\nx")]
    [InlineData("\"Customer ID,First Name\nLast Name\",National ID,Email,Phone,Birth Date,Created Date\nx")]
    public async Task Broken_quoting_in_the_header_is_a_header_problem_not_an_exception(string content)
    {
        var result = await Inspect(content);

        result.MissingColumns.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData(Header + ",\"Notes\nx")]
    [InlineData("Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,\"Created Date\nx")]
    public async Task Quote_left_open_at_the_end_of_the_header_line_is_reported(string content)
    {
        (await Inspect(content)).HasOpenQuote.ShouldBeTrue();
    }

    [Fact]
    public async Task Ordinary_quoted_header_has_no_open_quote()
    {
        (await Inspect("\"Customer ID\",First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date\nx")).HasOpenQuote.ShouldBeFalse();
    }

    [Fact]
    public async Task Header_written_in_turkish_capitals_matches()
    {
        var result = await Inspect("CUSTOMER İD,FİRST NAME,LAST NAME,NATİONAL İD,EMAİL,PHONE,BİRTH DATE,CREATED DATE\nx");

        result.MissingColumns.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(';')]
    [InlineData('\t')]
    public async Task Stray_quote_in_an_extra_column_before_the_required_ones_does_not_hide_the_delimiter(char delimiter)
    {
        var result = await Inspect(("Not\"lar," + Header).Replace(',', delimiter) + "\nx");

        result.Delimiter.ShouldBe(delimiter);
        result.MissingColumns.ShouldBeEmpty();
    }
}
