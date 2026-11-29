using System.Text;
using CustomerImport.Application.Uploads;
using CustomerImport.Domain.Exceptions;

namespace CustomerImport.UnitTests.Application.Uploads;

public class UploadInspectionStreamTests
{
    private static async Task<UploadInspectionStream> Drain(byte[] content, long maxBytes = 1_000_000)
    {
        var stream = new UploadInspectionStream(new MemoryStream(content), maxBytes);
        await stream.CopyToAsync(Stream.Null);
        return stream;
    }

    [Theory]
    [InlineData("h\na\nb\n", 2)]
    [InlineData("h\r\na\r\nb\r\n", 2)]
    [InlineData("h\na\nb", 2)] // no trailing newline
    [InlineData("h\n\na\n\r\n\nb\n", 2)] // blank lines do not count
    [InlineData("h\n", 0)]
    [InlineData("h", 0)]
    [InlineData("", 0)]
    public async Task Counts_non_blank_data_lines_after_the_header(string content, int expected)
    {
        var stream = await Drain(Encoding.UTF8.GetBytes(content));

        stream.DataRowCount.ShouldBe(expected);
        stream.BytesRead.ShouldBe(Encoding.UTF8.GetByteCount(content));
    }

    [Fact]
    public async Task Detects_nul_bytes()
    {
        var stream = await Drain([(byte)'a', 0, (byte)'\n']);

        stream.LooksLikeText.ShouldBeFalse();
    }

    [Fact]
    public async Task Detects_invalid_utf8()
    {
        var valid = await Drain(Encoding.UTF8.GetBytes("Ayşe,Öztürk,İğdır\n"));
        var invalid = await Drain([(byte)'a', 0xC3, 0x28, (byte)'\n']);

        valid.LooksLikeText.ShouldBeTrue();
        invalid.LooksLikeText.ShouldBeFalse();
    }

    [Fact]
    public async Task Truncated_multibyte_character_at_the_end_is_invalid()
    {
        (await ReadByteByByte([(byte)'a', 0xC5])).LooksLikeText.ShouldBeFalse();
    }

    [Fact]
    public async Task Invalid_sequence_split_between_reads_is_detected()
    {
        (await ReadByteByByte([(byte)'a', 0xC3, 0x28, (byte)'\n'])).LooksLikeText.ShouldBeFalse();
    }

    [Theory]
    [InlineData("h\ra\n")]
    [InlineData("h\na\r")]
    public async Task Bare_carriage_return_is_not_an_accepted_line_ending(string content)
    {
        (await Drain(Encoding.UTF8.GetBytes(content))).HasBareCarriageReturn.ShouldBeTrue();
        (await Drain(Encoding.UTF8.GetBytes("h\r\na\r\n"))).HasBareCarriageReturn.ShouldBeFalse();
    }

    [Fact]
    public async Task Lines_longer_than_the_limit_are_flagged()
    {
        var atLimit = new string('x', UploadInspectionStream.MaxLineBytes) + "\n";
        var overLimit = new string('x', UploadInspectionStream.MaxLineBytes + 1) + "\n";

        (await Drain(Encoding.UTF8.GetBytes(atLimit))).HasOverlongLine.ShouldBeFalse();
        (await Drain(Encoding.UTF8.GetBytes(overLimit))).HasOverlongLine.ShouldBeTrue();
    }

    private static async Task<UploadInspectionStream> ReadByteByByte(byte[] content)
    {
        var stream = new UploadInspectionStream(new MemoryStream(content), 100);
        var buffer = new byte[1];
        while (await stream.ReadAsync(buffer) > 0)
        {
        }

        return stream;
    }

    [Fact]
    public async Task Multibyte_characters_split_between_reads_are_still_valid()
    {
        var bytes = Encoding.UTF8.GetBytes("ş\n");
        var stream = new UploadInspectionStream(new MemoryStream(bytes), 100);
        var buffer = new byte[1];

        while (await stream.ReadAsync(buffer) > 0)
        {
        }

        stream.LooksLikeText.ShouldBeTrue();
    }

    [Fact]
    public async Task Exactly_the_limit_is_allowed_and_one_byte_more_is_rejected()
    {
        await Drain(new byte[10], maxBytes: 10);

        await Should.ThrowAsync<FileTooLargeException>(() => Drain(new byte[11], maxBytes: 10));
    }

    [Fact]
    public void Is_read_only()
    {
        using var stream = new UploadInspectionStream(new MemoryStream(), 10);

        stream.CanRead.ShouldBeTrue();
        stream.CanWrite.ShouldBeFalse();
        stream.CanSeek.ShouldBeFalse();
        Should.Throw<NotSupportedException>(() => stream.Write([1], 0, 1));
        Should.Throw<NotSupportedException>(() => stream.Seek(0, SeekOrigin.Begin));
    }
}
