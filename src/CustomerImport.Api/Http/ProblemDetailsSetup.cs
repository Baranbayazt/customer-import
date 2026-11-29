using System.Diagnostics;
using CustomerImport.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CustomerImport.Api.Http;

public static class ProblemDetailsSetup
{
    public static IServiceCollection AddApiProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            problem.Extensions["traceId"] = TraceId(context.HttpContext);
            var code = DefaultCode(problem.Status);
            if (problem.Extensions.TryAdd("code", code))
            {
                // Produced by the framework itself (unknown route, wrong method, unsupported body):
                // same shape and language as the API's own errors.
                problem.Title = ProblemFactory.TitleFor(problem.Status ?? StatusCodes.Status500InternalServerError);
                problem.Detail ??= DefaultDetail(problem.Status);
                problem.Type = "/errors/" + code.ToLowerInvariant().Replace('_', '-');
            }
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        // PostConfigure: AddControllers registers its own factory and would replace one set with Configure.
        services.PostConfigure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value is { Errors.Count: > 0 })
                .ToDictionary(entry => entry.Key, entry => entry.Value!.Errors.Select(e => e.ErrorMessage).ToArray());
            var problem = ProblemFactory.Create(
                StatusCodes.Status400BadRequest, ErrorCodes.InvalidRequest, "İstek alanları geçersiz.",
                new Dictionary<string, object?> { ["errors"] = errors, ["traceId"] = TraceId(context.HttpContext) });
            // JsonResult, not ObjectResult: a controller's [Produces("application/json")] rewrites an
            // ObjectResult's content type, and this response must stay application/problem+json.
            return new JsonResult(problem) { StatusCode = StatusCodes.Status400BadRequest, ContentType = "application/problem+json" };
        });
        // [Produces("application/json")] on a controller rewrites the content type of every object result,
        // problem bodies included; this filter runs after it and puts application/problem+json back.
        services.Configure<MvcOptions>(options => options.Filters.Add(new ProblemContentTypeFilter()));

        // Parser messages name internal types ("...could not be converted to CustomerImport...").
        services.Configure<JsonOptions>(options => options.AllowInputFormatterExceptionMessages = false);
        return services;
    }

    // Same id Serilog writes as @tr, so a client report can be matched to the log line.
    private static string TraceId(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;

    private static string DefaultDetail(int? status) => status switch
    {
        StatusCodes.Status404NotFound => "İstenen adres bulunamadı.",
        StatusCodes.Status405MethodNotAllowed => "Bu adres bu HTTP yöntemini desteklemiyor.",
        StatusCodes.Status415UnsupportedMediaType => "İstek gövdesinin içerik türü desteklenmiyor.",
        >= 500 => "Beklenmeyen bir hata oluştu.",
        _ => "İstek işlenemedi.",
    };

    // Responses produced by the framework itself (unknown route, wrong method...) still get a code.
    private static string DefaultCode(int? status) => status switch
    {
        StatusCodes.Status401Unauthorized => ErrorCodes.Unauthorized,
        StatusCodes.Status404NotFound => ErrorCodes.NotFound,
        StatusCodes.Status405MethodNotAllowed => ErrorCodes.MethodNotAllowed,
        StatusCodes.Status415UnsupportedMediaType => ErrorCodes.UnsupportedMediaType,
        >= 500 => ErrorCodes.InternalError,
        _ => ErrorCodes.InvalidRequest,
    };
}

/// <summary>Runs last among result filters, after any [Produces], so a problem body keeps its media type.</summary>
internal sealed class ProblemContentTypeFilter : IResultFilter, IOrderedFilter
{
    public int Order => int.MaxValue;

    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is ObjectResult { Value: ProblemDetails } result)
        {
            result.ContentTypes.Clear();
            result.ContentTypes.Add("application/problem+json");
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}
