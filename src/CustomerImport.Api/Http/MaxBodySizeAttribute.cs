using CustomerImport.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CustomerImport.Api.Http;

/// <summary>
/// Rejects a declared body above the limit before model binding reads it, and caps undeclared
/// (chunked) bodies through Kestrel's own limit.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MaxBodySizeAttribute(long bytes) : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var http = context.HttpContext;
        if (http.Request.ContentLength > bytes)
        {
            var problem = ProblemFactory.Create(
                StatusCodes.Status413PayloadTooLarge, ErrorCodes.RequestTooLarge, "İstek gövdesi çok büyük.");
            problem.Extensions["traceId"] = System.Diagnostics.Activity.Current?.Id ?? http.TraceIdentifier;
            context.Result = new JsonResult(problem) { StatusCode = StatusCodes.Status413PayloadTooLarge, ContentType = "application/problem+json" };
            return;
        }

        if (http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
        {
            feature.MaxRequestBodySize = bytes;
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
