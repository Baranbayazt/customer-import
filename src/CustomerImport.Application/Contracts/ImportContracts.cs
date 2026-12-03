namespace CustomerImport.Application.Contracts;

public sealed record ImportUpload(Stream Content, string FileName);

public sealed record ImportAcceptedResponse(
    Guid Id,
    string ReferenceNo,
    string FileName,
    long FileSizeBytes,
    int TotalRows,
    string Status,
    DateTimeOffset CreatedAt);

public sealed record ImportJobResponse(
    Guid Id,
    string ReferenceNo,
    string FileName,
    long FileSizeBytes,
    string Status,
    int TotalRows,
    int ProcessedRows,
    int SuccessRows,
    int InvalidRows,
    int DuplicateRows,
    double ProgressPercent,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? FailureReason,
    string? UploadedBy);
