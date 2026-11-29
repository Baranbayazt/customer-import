using System.Text;
using CustomerImport.Domain.Exceptions;

namespace CustomerImport.Application.Uploads;

/// <summary>
/// Read-only pass-through over the request body. While the bytes are copied to disk it enforces
/// the size limit, counts non-blank lines and checks that the content is UTF-8 text, so the file
/// is read exactly once at upload time.
/// </summary>
public sealed class UploadInspectionStream(Stream inner, long maxBytes) : Stream
{
    /// <summary>A legal record is a few hundred bytes; a far longer line is not a customer CSV.</summary>
    public const int MaxLineBytes = 64 * 1024;

    private readonly Decoder _utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true).GetDecoder();
    private readonly char[] _chars = new char[4096];
    private bool _lineHasContent;
    private bool _previousWasCarriageReturn;
    private int _lineLength;
    private int _nonBlankLines;

    public long BytesRead { get; private set; }

    public bool LooksLikeText { get; private set; } = true;

    /// <summary>Only \n and \r\n are accepted line endings (csv-format.md).</summary>
    public bool HasBareCarriageReturn { get; private set; }

    public bool HasOverlongLine { get; private set; }

    /// <summary>Non-blank physical lines minus the header. Quoted line breaks make this an estimate.</summary>
    /// <summary>Anything besides line breaks and a leading UTF-8 BOM.</summary>
    public bool HasContent => _nonBlankLines > 0 || _lineHasContent;

    public int DataRowCount => Math.Max(0, _nonBlankLines + (_lineHasContent ? 1 : 0) - 1);

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => BytesRead;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Inspect(buffer.AsSpan(offset, inner.Read(buffer, offset, count)));

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await inner.ReadAsync(buffer, cancellationToken);
        return Inspect(buffer.Span[..read]);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    private int Inspect(ReadOnlySpan<byte> chunk)
    {
        BytesRead += chunk.Length;
        if (BytesRead > maxBytes)
        {
            throw new FileTooLargeException(maxBytes / (1024 * 1024));
        }

        if (chunk.IsEmpty && _previousWasCarriageReturn)
        {
            HasBareCarriageReturn = true;
        }

        // A UTF-8 BOM at the very start is an encoding marker, not content.
        var scan = BytesRead == chunk.Length && chunk.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? chunk[3..] : chunk;
        foreach (var b in scan)
        {
            if (_previousWasCarriageReturn && b != (byte)'\n')
            {
                HasBareCarriageReturn = true;
            }

            _previousWasCarriageReturn = b == (byte)'\r';
            _lineLength = b == (byte)'\n' ? 0 : _lineLength + 1;
            HasOverlongLine |= _lineLength > MaxLineBytes;

            switch (b)
            {
                case (byte)'\n':
                    _nonBlankLines += _lineHasContent ? 1 : 0;
                    _lineHasContent = false;
                    break;
                case (byte)'\r':
                    break;
                case 0:
                    LooksLikeText = false;
                    _lineHasContent = true;
                    break;
                default:
                    _lineHasContent = true;
                    break;
            }
        }

        if (LooksLikeText)
        {
            LooksLikeText = IsValidUtf8(chunk, flush: chunk.IsEmpty);
        }

        return chunk.Length;
    }

    // Convert (unlike GetCharCount) carries decoder state across calls, so a character split
    // between two reads is still recognised as valid.
    private bool IsValidUtf8(ReadOnlySpan<byte> chunk, bool flush)
    {
        try
        {
            bool completed;
            do
            {
                _utf8.Convert(chunk, _chars, flush, out var bytesUsed, out _, out completed);
                chunk = chunk[bytesUsed..];
            }
            while (!completed);

            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
