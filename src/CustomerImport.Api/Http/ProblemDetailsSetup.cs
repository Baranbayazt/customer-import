using System.Diagnostics;
using CustomerImport.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.Api.Http;

public static class ProblemDetailsSetup
{
    public static IServiceCollection AddApiProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            // Same id Serilog writes as @tr, so a client report can be matched to the log line.
            context.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
            context.ProblemDetails.Extensions.TryAdd("code", DefaultCode(context.ProblemDetails.Status));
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
                new Dictionary<string, object?> { ["errors"] = errors });
            // JsonResult, not ObjectResult: a controller's [Produces("application/json")] rewrites an
            // ObjectResult's content type, and this response must stay application/problem+json.
            return new JsonResult(problem) { StatusCode = StatusCodes.Status400BadRequest, ContentType = "application/problem+json" };
        });
        // Parser messages name internal types ("...could not be converted to CustomerImport...").
        services.Configure<JsonOptions>(options => options.AllowInputFormatterExceptionMessages = false);
        return services;
    }

    // Responses produced by the framework itself (unknown route, wrong method...) still get a code.
    private static string DefaultCode(int? status) => status switch
    {
        StatusCodes.Status401Unauthorized => ErrorCodes.Unauthorized,
        StatusCodes.Status404NotFound => ErrorCodes.NotFound,
        StatusCodes.Status415UnsupportedMediaType => ErrorCodes.UnsupportedMediaType,
        >= 500 => ErrorCodes.InternalError,
        _ => ErrorCodes.InvalidRequest,
    };
}
