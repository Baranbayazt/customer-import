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

    private async Task<(List<CsvRow> Rows, MalformedFileException Error)> ReadUntilStop(string content)
    {
        var rows = new List<CsvRow>();
        var error = await Should.ThrowAsync<MalformedFileException>(async () =>
        {
            await foreach (var row in _sut.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(content)), ',', CancellationToken.None))
            {
                rows.Add(row);
            }
        });
        return (rows, error);
    }

    // A line break inside quotes cannot be told apart from a stray quote that swallowed the lines
    // after it, and no customer field needs one, so reading stops at the record's first line.
    [Fact]
    public async Task Quoted_line_break_stops_reading_at_the_record_start_and_keeps_earlier_rows()
    {
        var (rows, error) = await ReadUntilStop($"{Header}\nC0,A,B,1,e,p,b,c\nC1,\"Ali\nVeli\",B,1,e,p,b,c\nC2,A,B,1,e,p,b,c\n");

        error.RowNumber.ShouldBe(3);
        rows.Select(r => r.RowNumber).ShouldBe([2]);
    }

    [Fact]
    public async Task Stray_quote_that_closes_an_earlier_one_with_the_right_width_still_stops()
    {
        var content = $"{Header},Notes\nC1,A,B,1,e,p,b,c,ok\nC2,A,B,1,e,p,b,c,\"not kapandi\n"
            + string.Join("", Enumerable.Range(3, 50).Select(i => $"C{i},A,B,1,e,p,b,c,n\n")) + "son\"\nC99,A,B,1,e,p,b,c,x\n";

        var (rows, error) = await ReadUntilStop(content);

        error.RowNumber.ShouldBe(3);
        rows.Select(r => r.RowNumber).ShouldBe([2]);
    }

    [Fact]
    public async Task Broken_row_with_a_balanced_quoted_line_break_stops_at_its_first_line()
    {
        var (_, error) = await ReadUntilStop($"{Header}\nC0,A,B,1,e,p,b,c\nC1,\"Ali\nVeli\",B,1,e,p,b,c,extra\nC2,A,B,1,e,p,b,c\n");

        error.RowNumber.ShouldBe(3);
    }

    [Theory]
    [InlineData("C-X,\"Ayse,B,1,e,p,b,c\nC3,A,B,1,e,p,b,c\n")]
    [InlineData("C-X,\"Ayse,B,1,e,p,b,c\nC3,A,B,1,e,p,b,c\nC4,A\"B,1,e,p,b,c\n")]
    public async Task Stop_line_skips_blank_lines_before_the_broken_record(string tail)
    {
        var (_, error) = await ReadUntilStop($"{Header}\nC1,A,B,1,e,p,b,c\n\n\n{tail}");

        error.RowNumber.ShouldBe(5);
    }

    [Fact]
    public async Task Stray_quote_in_an_extra_header_column_is_not_blamed_on_the_first_data_row()
    {
        var rows = await Read($"{Header},No\"te\nC1,A,B,1,e,p,b,c,x\nC2,A,B,1,e,p,b,c,x\n");

        rows.Select(r => r.Fields is null).ShouldBe([false, false]);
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

    [Theory]
    [InlineData("\n")]
    [InlineData("")]
    public async Task Unclosed_quote_stops_reading_with_its_start_line_instead_of_swallowing_the_file(string trailing)
    {
        var content = $"{Header}\nC1,A,B,1,e,p,b,c\nC2,\"A,B,1,e,p,b,c\n{string.Join('\n', Enumerable.Repeat("C3,A,B,1,e,p,b,c", 2_000))}{trailing}";
        var rows = new List<CsvRow>();

        var ex = await Should.ThrowAsync<MalformedFileException>(async () =>
        {
            await foreach (var row in _sut.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(content)), ',', CancellationToken.None))
            {
                rows.Add(row);
            }
        });

        ex.RowNumber.ShouldBe(3);
        rows.Select(r => r.RowNumber).ShouldBe([2]);
    }

    [Fact]
    public async Task Unclosed_quote_near_the_end_of_the_file_is_not_silently_merged_with_later_rows()
    {
        var content = $"{Header}\nC1,A,B,1,e,p,b,c\nC2,\"A,B,1,e,p,b,c\nC3,A,B,1,e,p,b,c\nC4,A,B,1,e,p,b,c\n";

        var ex = await Should.ThrowAsync<MalformedFileException>(async () =>
        {
            await foreach (var _ in _sut.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(content)), ',', CancellationToken.None))
            {
            }
        });

        ex.RowNumber.ShouldBe(3);
    }

    [Fact]
    public async Task Unclosed_quote_closed_by_a_later_stray_quote_stops_instead_of_swallowing_the_rows_between()
    {
        var content = $"{Header}\nC1,A,B,1,e,p,b,c\nC2,\"Kaya,B,1,e,p,b,c\nC3,A,B,1,e,p,b,c\nC4,A,B,1,e,p,b,c\nC5,Ka\"ya,B,1,e,p,b,c\nC6,A,B,1,e,p,b,c\n";
        var rows = new List<CsvRow>();

        var ex = await Should.ThrowAsync<MalformedFileException>(async () =>
        {
            await foreach (var row in _sut.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(content)), ',', CancellationToken.None))
            {
                rows.Add(row);
            }
        });

        ex.RowNumber.ShouldBe(3);
        rows.Select(r => r.RowNumber).ShouldBe([2]);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\n\n\n")]
    [InlineData("\r\n")]
    public async Task Unclosed_quote_on_the_last_line_reports_that_line_whatever_line_breaks_follow(string trailing)
    {
        var content = $"{Header}\nC1,A,B,1,e,p,b,c\nC2,\"A,B,1,e,p,b,c{trailing}";

        var ex = await Should.ThrowAsync<MalformedFileException>(async () =>
        {
            await foreach (var _ in _sut.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(content)), ',', CancellationToken.None))
            {
            }
        });

        ex.RowNumber.ShouldBe(3);
    }

    [Fact]
    public async Task Long_unquoted_field_is_an_ordinary_row_and_reading_continues()
    {
        var rows = await Read($"{Header}\nC1,{new string('a', 5_000)},B,1,e,p,b,c\nC2,A,B,1,e,p,b,c\n");

        rows.Select(r => r.RowNumber).ShouldBe([2, 3]);
        rows[0].Fields!.FirstName.Length.ShouldBe(5_000);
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

    [Fact]
    public async Task Open_quote_longer_than_the_field_limit_reports_its_own_line_after_blank_lines()
    {
        var content = $"{Header}\nC1,A,B,1,e,p,b,c\n\n\nC-X,\"Ayse,B,1,e,p,b,c\n"
            + string.Join("\n", Enumerable.Repeat("C3,Ali,Veli,10000000146,ali@ornek.com,05321234567,1990-04-12,2024-01-15", 1_000));

        var (rows, error) = await ReadUntilStop(content);

        error.RowNumber.ShouldBe(5);
        rows.Select(r => r.RowNumber).ShouldBe([2]);
    }

    [Fact]
    public async Task Open_quote_stops_reading_at_its_line_instead_of_pulling_the_rest_of_the_file_into_memory()
    {
        // Every field stays under the 64 KB field limit: the quote closes and a new one opens on each
        // line, so only the record as a whole grows (12 MB here).
        var chunk = new string('a', 30_000);
        var tail = string.Concat(Enumerable.Repeat($"\n{chunk}\",\"{chunk}", 200));
        var bytes = Encoding.UTF8.GetBytes($"{Header}\nC1,A,B,1,e,p,b,c\nC2,\"{chunk}{tail}\n\"\n");
        var rows = new List<CsvRow>();

        var error = await Should.ThrowAsync<MalformedFileException>(async () =>
        {
            await foreach (var row in _sut.ReadAsync(new ReadLimitStream(bytes, maxBytes: 512 * 1024), ',', CancellationToken.None))
            {
                rows.Add(row);
            }
        });

        error.RowNumber.ShouldBe(3);
        rows.Select(r => r.RowNumber).ShouldBe([2]);
    }

    /// <summary>Fails the test if more than <c>maxBytes</c> are read: the reader must not run ahead.</summary>
    private sealed class ReadLimitStream(byte[] content, int maxBytes) : MemoryStream(content)
    {
        public override int Read(byte[] buffer, int offset, int count) => Check(base.Read(buffer, offset, count));

        public override int Read(Span<byte> buffer) => Check(base.Read(buffer));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromResult(Read(buffer, offset, count));

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Read(buffer.Span));

        private int Check(int read) => Position > maxBytes ? throw new InvalidOperationException($"Read past {maxBytes} bytes") : read;
    }

    [Fact]
    public async Task Row_with_more_fields_than_the_header_is_malformed()
    {
        var rows = await Read($"{Header}\nC1,A,B,1,e,p,b,c,extra\n");

        rows.ShouldHaveSingleItem().Fields.ShouldBeNull();
    }

    [Fact]
    public async Task With_a_repeated_header_column_the_first_one_is_used()
    {
        var rows = await Read($"{Header},First Name\nC1,Ayşe,B,1,e,p,b,c,Ignored\n");

        rows[0].Fields!.FirstName.ShouldBe("Ayşe");
    }

    [Fact]
    public async Task Escaped_quote_does_not_close_an_open_field()
    {
        var (_, error) = await ReadUntilStop($"{Header}\nC1,A,B,1,e,p,b,c\nC2,\"a\"\"b,B,1,e,p,b,c\n");

        error.RowNumber.ShouldBe(3);
    }
}
