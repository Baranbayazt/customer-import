using System.Text;
using CustomerImport.Application.Abstractions;
using CustomerImport.Infrastructure.Csv;

namespace CustomerImport.UnitTests.Infrastructure.Csv;

public class CsvRowReaderTests
{
    private const string Header = "Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date";
    private readonly CsvRowReader _sut = new();

    private async Task<List<CsvRow>> Read(string content, char delimiter = ',')
    {
        var rows = new List<CsvRow>();
        await foreach (var row in _sut.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(content)), delimiter, CancellationToken.None))
        {
            rows.Add(row);
        }

        return rows;
    }

    [Fact]
    public async Task Maps_fields_by_header_name_and_reports_physical_row_numbers()
    {
        var rows = await Read($"{Header}\nC1,Ayşe,Yılmaz,10000000146,a@b.com,05321234567,1990-04-12,2024-01-15\n");

        var row = rows.ShouldHaveSingleItem();
        row.RowNumber.ShouldBe(2);
        row.RawLine.ShouldBe("C1,Ayşe,Yılmaz,10000000146,a@b.com,05321234567,1990-04-12,2024-01-15");
        row.Fields.ShouldBe(new CustomerImport.Domain.Validation.CustomerFields(
            "C1", "Ayşe", "Yılmaz", "10000000146", "a@b.com", "05321234567", "1990-04-12", "2024-01-15"));
    }

    [Fact]
    public async Task Column_order_in_the_file_does_not_matter()
    {
        var rows = await Read("Email;Customer ID;First Name;Last Name;National ID;Phone;Birth Date;Created Date\na@b.com;C1;A;B;10000000146;5321234567;1990-04-12;2024-01-15\n", ';');

        rows[0].Fields!.Email.ShouldBe("a@b.com");
        rows[0].Fields!.CustomerId.ShouldBe("C1");
    }

    [Fact]
    public async Task Quoted_multi_line_field_keeps_the_start_line_and_later_rows_stay_aligned()
    {
        var content = $"{Header}\nC1,\"Ali\nVeli\",B,1,e,p,b,c\nC2,A,B,1,e,p,b,c\n";

        var rows = await Read(content);

        rows.Select(r => r.RowNumber).ShouldBe([2, 4]);
        rows[0].Fields!.FirstName.ShouldBe("Ali\nVeli");
    }

    [Fact]
    public async Task Blank_lines_are_skipped_but_still_count_for_line_numbers()
    {
        var rows = await Read($"{Header}\r\n\r\nC1,A,B,1,e,p,b,c\r\n\r\nC2,A,B,1,e,p,b,c");

        rows.Select(r => r.RowNumber).ShouldBe([3, 5]);
        rows[1].RawLine.ShouldBe("C2,A,B,1,e,p,b,c");
    }

    [Fact]
    public async Task Wrong_column_count_and_stray_quotes_produce_malformed_rows_without_stopping()
    {
        var content = $"{Header}\nC1,A,B\nC2,A\"x,B,1,e,p,b,c\nC3,A,B,1,e,p,b,c\n";

        var rows = await Read(content);

        rows.Select(r => (r.RowNumber, r.Fields is null)).ShouldBe([(2, true), (3, true), (4, false)]);
        rows[0].RawLine.ShouldBe("C1,A,B");
    }

    [Fact]
    public async Task Extra_columns_are_ignored()
    {
        var rows = await Read($"{Header},Note\nC1,A,B,1,e,p,b,c,extra\n");

        rows[0].Fields.ShouldNotBeNull();
    }

    [Fact]
    public async Task Header_only_file_has_no_rows()
    {
        (await Read(Header + "\n")).ShouldBeEmpty();
    }
}
