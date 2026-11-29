namespace CustomerImport.Domain.Exceptions;

/// <summary>An expected business failure that the API turns into a Problem Details response.</summary>
public abstract class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    public virtual IReadOnlyDictionary<string, object?> Extensions { get; } = new Dictionary<string, object?>();
}

public sealed class NotFoundException(string message) : DomainException(ErrorCodes.NotFound, message);

public sealed class AuthenticationFailedException(string code, string message) : DomainException(code, message);

public sealed class ImportNotFinishedException()
    : DomainException(ErrorCodes.ImportNotFinished, "İşlem henüz tamamlanmadı; özet işlem bitince hazır olur.");

public sealed class FileTooLargeException(long maxMegabytes)
    : DomainException(ErrorCodes.FileTooLarge, $"Dosya boyutu sınırı aşıldı (en fazla {maxMegabytes} MB).");

public sealed class UnsupportedMediaTypeException()
    : DomainException(ErrorCodes.UnsupportedMediaType, "İstek multipart/form-data olarak gönderilmeli.");

public sealed class ValidationFailedException(
    string code,
    string message,
    IReadOnlyDictionary<string, object?>? extensions = null) : DomainException(code, message)
{
    public override IReadOnlyDictionary<string, object?> Extensions { get; } =
        extensions ?? new Dictionary<string, object?>();
}
