namespace CustomerImport.Domain.Exceptions;

/// <summary>Stable, machine-readable codes returned in the <c>code</c> field of error responses.</summary>
public static class ErrorCodes
{
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccountDisabled = "ACCOUNT_DISABLED";
    public const string NotFound = "NOT_FOUND";
    public const string MethodNotAllowed = "METHOD_NOT_ALLOWED";
    public const string FileMissing = "FILE_MISSING";
    public const string FileEmpty = "FILE_EMPTY";
    public const string FileNotCsv = "FILE_NOT_CSV";
    public const string HeaderInvalid = "HEADER_INVALID";
    public const string TooManyRows = "TOO_MANY_ROWS";
    public const string FileTooLarge = "FILE_TOO_LARGE";
    public const string RequestTooLarge = "REQUEST_TOO_LARGE";
    public const string UnsupportedMediaType = "UNSUPPORTED_MEDIA_TYPE";
    public const string ImportNotFinished = "IMPORT_NOT_FINISHED";
    public const string InternalError = "INTERNAL_ERROR";
}
