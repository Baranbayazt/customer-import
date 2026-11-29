using CustomerImport.Application.Options;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace CustomerImport.Api.Http;

/// <summary>Kestrel's 30 MB default would reject large CSVs; allow the file limit plus multipart overhead.</summary>
internal sealed class KestrelLimitsSetup(IOptions<ImportOptions> import) : IConfigureOptions<KestrelServerOptions>
{
    private const long MultipartOverheadBytes = 1024 * 1024;

    public void Configure(KestrelServerOptions options) =>
        options.Limits.MaxRequestBodySize = import.Value.MaxFileSizeBytes + MultipartOverheadBytes;
}
