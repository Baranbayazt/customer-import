using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.Api.Http;

/// <summary>Builds RFC 9457 bodies with the project's stable <c>code</c> extension.</summary>
public static class ProblemFactory
{
    private static readonly Dictionary<int, string> Titles = new()
    {
        [StatusCodes.Status400BadRequest] = "İstek geçersiz",
        [StatusCodes.Status401Unauthorized] = "Kimlik doğrulanamadı",
        [StatusCodes.Status403Forbidden] = "Yetkiniz yok",
        [StatusCodes.Status404NotFound] = "Kayıt bulunamadı",
        [StatusCodes.Status405MethodNotAllowed] = "Yöntem desteklenmiyor",
        [StatusCodes.Status409Conflict] = "İşlem uygun durumda değil",
        [StatusCodes.Status413PayloadTooLarge] = "Dosya çok büyük",
        [StatusCodes.Status415UnsupportedMediaType] = "Desteklenmeyen içerik türü",
        [StatusCodes.Status500InternalServerError] = "Sunucu hatası",
    };

    public static string TitleFor(int status) => Titles.GetValueOrDefault(status, "Hata");

    public static ProblemDetails Create(int status, string code, string detail, IReadOnlyDictionary<string, object?>? extensions = null)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = TitleFor(status),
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
