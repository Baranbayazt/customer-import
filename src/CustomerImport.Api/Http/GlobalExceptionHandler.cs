using CustomerImport.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.Api.Http;

/// <summary>Single place where exceptions become RFC 9457 responses with a stable <c>code</c>.</summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    // nginx's convention for "client closed request"; nobody is listening for a body any more.
    public const int ClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogInformation("Request aborted by the client");
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        var (status, code, detail, extensions) = Map(exception);

        if (status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception");
        }

        httpContext.Response.StatusCode = status;
        var problem = ProblemFactory.Create(status, code, detail, extensions);
        var context = new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem, Exception = exception };
        if (await problemDetails.TryWriteAsync(context))
        {
            return true;
        }

        // The writer declines when Accept does not allow JSON (e.g. text/csv from the export button).
        // An API error is still JSON; reporting "not handled" would lose the code and log a stack trace.
        await httpContext.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", cancellationToken);
        return true;
    }

    private static (int Status, string Code, string Detail, IReadOnlyDictionary<string, object?> Extensions) Map(Exception exception) =>
        exception switch
        {
            AuthenticationFailedException e => (StatusCodes.Status401Unauthorized, e.Code, e.Message, e.Extensions),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Code, e.Message, e.Extensions),
            ImportNotFinishedException e => (StatusCodes.Status409Conflict, e.Code, e.Message, e.Extensions),
            UnsupportedMediaTypeException e => (StatusCodes.Status415UnsupportedMediaType, e.Code, e.Message, e.Extensions),
            FileTooLargeException e => (StatusCodes.Status413PayloadTooLarge, e.Code, e.Message, e.Extensions),
            DomainException e => (StatusCodes.Status400BadRequest, e.Code, e.Message, e.Extensions),
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } =>
                (StatusCodes.Status413PayloadTooLarge, ErrorCodes.FileTooLarge, "İstek gövdesi boyut sınırını aşıyor.", Empty),
            BadHttpRequestException e =>
                (e.StatusCode, ErrorCodes.InvalidRequest, "İstek okunamadı.", Empty),
            _ => (StatusCodes.Status500InternalServerError, ErrorCodes.InternalError, "Beklenmeyen bir hata oluştu.", Empty),
        };

    private static readonly IReadOnlyDictionary<string, object?> Empty = new Dictionary<string, object?>();
}
