using System.Runtime.CompilerServices;
using System.Text;
using CustomerImport.Domain.Imports;
using CustomerImport.Infrastructure.Csv;

namespace CustomerImport.UnitTests.Infrastructure.Csv;

public class CsvErrorReportWriterTests
{
    private static async IAsyncEnumerable<ImportRowError> Rows(params ImportRowError[] rows)
    {
        foreach (var row in rows)
        {
            await Task.Yield();
            yield return row;
        }
    }

    private static ImportRowError Error(int row, ImportErrorType type, string[] codes, string message, string raw)
    {
        var error = (ImportRowError)RuntimeHelpers.GetUninitializedObject(typeof(ImportRowError));
        foreach (var (name, value) in new (string, object)[] { ("RowNumber", row), ("ErrorType", type), ("ErrorCodes", codes), ("ErrorMessage", message), ("RawLine", raw) })
        {
            typeof(ImportRowError).GetProperty(name)!.SetValue(error, value);
        }

        return error;
    }

    [Fact]
    public async Task Writes_utf8_bom_header_crlf_joined_codes_and_escaped_cells()
    {
        var destination = new AsyncOnlyStream();

        await new CsvErrorReportWriter().WriteAsync(destination, Rows(
            Error(4, ImportErrorType.Validation, ["INVALID_EMAIL", "INVALID_PHONE"], "E-posta adresi geçersiz. Telefon numarası geçersiz.", "C-3,Zeynep,Kaya"),
            Error(5, ImportErrorType.Duplicate, ["DUPLICATE_NATIONAL_ID_IN_FILE"], "Tekrar.", "=cmd|' /C calc'!A0")), CancellationToken.None);

        var bytes = destination.ToArray();
        bytes[..3].ShouldBe(new byte[] { 0xEF, 0xBB, 0xBF });
        Encoding.UTF8.GetString(bytes[3..]).ShouldBe(
            "Row Number,Error Type,Error Codes,Error Message,Raw Line\r\n" +
            "4,Validation,INVALID_EMAIL|INVALID_PHONE,E-posta adresi geçersiz. Telefon numarası geçersiz.,\"C-3,Zeynep,Kaya\"\r\n" +
            "5,Duplicate,DUPLICATE_NATIONAL_ID_IN_FILE,Tekrar.,'=cmd|' /C calc'!A0\r\n");
    }

    [Fact]
    public async Task Empty_report_still_has_the_header()
    {
        var destination = new AsyncOnlyStream();

        await new CsvErrorReportWriter().WriteAsync(destination, Rows(), CancellationToken.None);

        Encoding.UTF8.GetString(destination.ToArray()[3..]).ShouldBe("Row Number,Error Type,Error Codes,Error Message,Raw Line\r\n");
    }

    /// <summary>Kestrel forbids synchronous writes; this stream fails the same way.</summary>
    private sealed class AsyncOnlyStream : Stream
    {
        private readonly MemoryStream _buffer = new();

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => _buffer.Length;

        public override long Position { get => _buffer.Position; set => throw new NotSupportedException(); }

        public byte[] ToArray() => _buffer.ToArray();

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _buffer.Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override void Write(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Synchronous write.");

        public override void Flush() => throw new InvalidOperationException("Synchronous flush.");

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Nothing_is_written_when_reading_the_first_row_fails()
    {
        var destination = new MemoryStream();

        await Should.ThrowAsync<InvalidOperationException>(() =>
            new CsvErrorReportWriter().WriteAsync(destination, Failing(), CancellationToken.None));

        destination.Length.ShouldBe(0);
    }

    private static async IAsyncEnumerable<ImportRowError> Failing()
    {
        await Task.Yield();
        throw new InvalidOperationException("database unavailable");
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }
}
