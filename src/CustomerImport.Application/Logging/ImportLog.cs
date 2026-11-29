using Microsoft.Extensions.Logging;

namespace CustomerImport.Application.Logging;

/// <summary>
/// Job lifecycle events (FR-032). Fixed templates carry only job identifiers and counts, which
/// makes it structurally hard to log a national ID, e-mail or phone number by accident.
/// </summary>
public static partial class ImportLog
{
    [LoggerMessage(1001, LogLevel.Information, "Import {ReferenceNo} accepted as job {ImportJobId} with an estimated {TotalRows} rows")]
    public static partial void Accepted(ILogger logger, string referenceNo, Guid importJobId, int totalRows);

    [LoggerMessage(1002, LogLevel.Information, "Import {ReferenceNo} started")]
    public static partial void Started(ILogger logger, string referenceNo);

    [LoggerMessage(1003, LogLevel.Information, "Import {ReferenceNo} resumed after row {LastCommittedRow}")]
    public static partial void Resumed(ILogger logger, string referenceNo, int lastCommittedRow);

    [LoggerMessage(1004, LogLevel.Information, "Import {ReferenceNo} finished as {Status}: {SuccessRows} imported, {InvalidRows} invalid, {DuplicateRows} duplicate")]
    public static partial void Finished(ILogger logger, string referenceNo, string status, int successRows, int invalidRows, int duplicateRows);

    [LoggerMessage(1005, LogLevel.Warning, "Import {ReferenceNo} stopped: the stored file could not be read")]
    public static partial void FileUnreadable(ILogger logger, string referenceNo);

    [LoggerMessage(1006, LogLevel.Error, "Import {ReferenceNo} stopped by an unexpected error")]
    public static partial void Failed(ILogger logger, Exception exception, string referenceNo);

    [LoggerMessage(1007, LogLevel.Warning, "{Count} interrupted import(s) returned to the queue after restart")]
    public static partial void InterruptedJobsReset(ILogger logger, int count);

    [LoggerMessage(1008, LogLevel.Error, "Import worker loop failed; it will retry after the poll interval")]
    public static partial void WorkerLoopFailed(ILogger logger, Exception exception);

    [LoggerMessage(1009, LogLevel.Warning, "Could not delete a rejected upload from storage")]
    public static partial void CleanupFailed(ILogger logger, Exception exception);

    [LoggerMessage(1010, LogLevel.Error, "Outcome of import job {ImportJobId} could not be recorded; marking it as interrupted")]
    public static partial void OutcomeNotRecorded(ILogger logger, Exception exception, Guid importJobId);

    [LoggerMessage(1012, LogLevel.Warning, "Import job {ImportJobId} could not be returned to the queue yet; retrying")]
    public static partial void ReleaseRetry(ILogger logger, Exception exception, Guid importJobId);

    [LoggerMessage(1015, LogLevel.Error, "Interrupted imports could not be returned to the queue at startup; they are reset at the next start")]
    public static partial void ResetSkipped(ILogger logger, Exception exception);

    [LoggerMessage(1013, LogLevel.Error, "Interrupted imports could not be returned to the queue at startup; retrying")]
    public static partial void ResetFailed(ILogger logger, Exception exception);

    [LoggerMessage(1011, LogLevel.Warning, "Import job {ImportJobId} hit a transient database error; returning it to the queue")]
    public static partial void TransientFailure(ILogger logger, Exception exception, Guid importJobId);
}
