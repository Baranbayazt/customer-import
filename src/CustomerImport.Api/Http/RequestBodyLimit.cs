using Microsoft.AspNetCore.Http.Features;

namespace CustomerImport.Api.Http;

/// <summary>
/// Kestrel's default body limit (30 MB) stays in force everywhere; only the upload request is
/// allowed to carry a full-size CSV.
/// </summary>
public static class RequestBodyLimit
{
    public const long MultipartOverheadBytes = 1024 * 1024;

    public static void Allow(HttpContext context, long maxFileSizeBytes)
    {
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
        {
            feature.MaxRequestBodySize = maxFileSizeBytes + MultipartOverheadBytes;
        }
    }
}
