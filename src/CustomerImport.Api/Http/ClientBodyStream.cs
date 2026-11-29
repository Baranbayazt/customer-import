using CustomerImport.Domain.Exceptions;

namespace CustomerImport.Api.Http;

/// <summary>
/// Wraps the uploaded part of the request so that a broken or truncated multipart body is reported
/// as the client's 400, while disk errors on our side remain genuine 500s.
/// </summary>
internal sealed class ClientBodyStream(Stream inner) : Stream
{
    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        try
        {
            return await inner.ReadAsync(buffer, cancellationToken);
        }
        catch (Exception exception) when (IsMalformedBody(exception))
        {
            throw MultipartFileReader.Malformed();
        }
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    // BadHttpRequestException (e.g. Kestrel's 413) keeps its own status.
    internal static bool IsMalformedBody(Exception exception) =>
        exception is (IOException or InvalidDataException) and not BadHttpRequestException;
}
