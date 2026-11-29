using CustomerImport.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.Api.Infrastructure;

/// <summary>Single place where exceptions become RFC 9457 responses with a stable <c>code</c>.</summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code, detail, extensions) = Map(exception);

        if (status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception");
        }

        httpContext.Response.StatusCode = status;
        var problem = ProblemFactory.Create(status, code, detail, extensions);
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static (int Status, string Code, string Detail, IReadOnlyDictionary<string, object?> Extensions) Map(Exception exception) =>
        exception switch
        {
            AuthenticationFailedException e => (StatusCodes.Status401Unauthorized, e.Code, e.Message, e.Extensions),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Code, e.Message, e.Extensions),
            ImportNotFinishedException e => (StatusCodes.Status409Conflict, e.Code, e.Message, e.Extensions),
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

public static class ProblemFactory
{
    private static readonly Dictionary<int, string> Titles = new()
    {
        [StatusCodes.Status400BadRequest] = "İstek geçersiz",
        [StatusCodes.Status401Unauthorized] = "Kimlik doğrulanamadı",
        [StatusCodes.Status404NotFound] = "Kayıt bulunamadı",
        [StatusCodes.Status409Conflict] = "İşlem uygun durumda değil",
        [StatusCodes.Status413PayloadTooLarge] = "Dosya çok büyük",
        [StatusCodes.Status415UnsupportedMediaType] = "Desteklenmeyen içerik türü",
        [StatusCodes.Status500InternalServerError] = "Sunucu hatası",
    };

    public static ProblemDetails Create(int status, string code, string detail, IReadOnlyDictionary<string, object?>? extensions = null)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = Titles.GetValueOrDefault(status, "Hata"),
            Detail = detail,
            Type = "/errors/" + code.ToLowerInvariant().Replace('_', '-'),
        };
        problem.Extensions["code"] = code;
        foreach (var (key, value) in extensions ?? new Dictionary<string, object?>())
        {
            problem.Extensions[key] = value;
        }

        return problem;
    }
}
