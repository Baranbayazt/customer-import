using CustomerImport.Domain.Exceptions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace CustomerImport.Api.Http;

/// <summary>
/// Hands the "file" part of a multipart body to the caller as an unbuffered stream. Unlike
/// IFormFile, nothing is buffered to memory or to a second temp file first.
/// </summary>
public static class MultipartFileReader
{
    public const string FileFieldName = "file";

    public static async Task<T> ReadSingleFileAsync<T>(HttpRequest request, Func<Stream, string, Task<T>> onFile, CancellationToken cancellationToken)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var mediaType)
            || !mediaType.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase)
            || HeaderUtilities.RemoveQuotes(mediaType.Boundary).Value is not { Length: > 0 and <= 70 } boundary)
        {
            throw new UnsupportedMediaTypeException();
        }

        // The size limit is enforced while streaming (UploadInspectionStream), not by the reader.
        var reader = new MultipartReader(boundary, request.Body) { BodyLengthLimit = null };
        while (await NextSectionAsync(reader, cancellationToken) is { } section)
        {
            if (ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
                && disposition.IsFileDisposition()
                && disposition.Name.Equals(FileFieldName, StringComparison.Ordinal))
            {
                var fileName = HeaderUtilities.RemoveQuotes(disposition.FileNameStar.HasValue ? disposition.FileNameStar : disposition.FileName).Value ?? string.Empty;
                // Control characters have no place in a file name, and a NUL cannot be stored in PostgreSQL.
                fileName = string.Concat(fileName.Where(c => !char.IsControl(c)));
                return await onFile(new ClientBodyStream(section.Body), fileName);
            }
        }

        throw new ValidationFailedException(ErrorCodes.FileMissing, "İstekte 'file' adlı bir dosya parçası yok.");
    }

    internal static ValidationFailedException Malformed() =>
        new(ErrorCodes.InvalidRequest, "Multipart istek gövdesi eksik ya da bozuk.");

    private static async Task<MultipartSection?> NextSectionAsync(MultipartReader reader, CancellationToken cancellationToken)
    {
        try
        {
            return await reader.ReadNextSectionAsync(cancellationToken);
        }
        catch (Exception exception) when (ClientBodyStream.IsMalformedBody(exception))
        {
            throw Malformed();
        }
    }
}
