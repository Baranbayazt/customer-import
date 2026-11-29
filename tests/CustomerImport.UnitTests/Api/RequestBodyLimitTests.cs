using CustomerImport.Api.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace CustomerImport.UnitTests.Api;

public class RequestBodyLimitTests
{
    [Fact]
    public void Raises_the_limit_for_this_request_only_when_the_server_allows_it()
    {
        var feature = new LimitFeature();
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);

        RequestBodyLimit.Allow(context, 1_000);

        feature.MaxRequestBodySize.ShouldBe(1_000 + RequestBodyLimit.MultipartOverheadBytes);
    }

    [Fact]
    public void Read_only_feature_or_no_feature_is_left_alone()
    {
        var readOnly = new LimitFeature { IsReadOnly = true, MaxRequestBodySize = 5 };
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(readOnly);

        RequestBodyLimit.Allow(context, 1_000);
        RequestBodyLimit.Allow(new DefaultHttpContext(), 1_000);

        readOnly.MaxRequestBodySize.ShouldBe(5);
    }

    private sealed class LimitFeature : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly { get; init; }

        public long? MaxRequestBodySize { get; set; } = 30_000_000;
    }
}
