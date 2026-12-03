using CustomerImport.Application.Contracts;
using CustomerImport.Domain.Imports;

namespace CustomerImport.Application.Mapping;

public static class ImportJobMapper
{
    public static ImportAcceptedResponse ToAccepted(ImportJob job) => new(
        job.Id, job.ReferenceNo, job.OriginalFileName, job.FileSizeBytes, job.TotalRows, job.Status.ToString(), job.CreatedDate);

    public static ImportJobResponse ToResponse(ImportJob job, string? uploadedBy = null) => new(
        job.Id,
        job.ReferenceNo,
        job.OriginalFileName,
        job.FileSizeBytes,
        job.Status.ToString(),
        job.TotalRows,
        job.ProcessedRows,
        job.SuccessRows,
        job.InvalidRows,
        job.DuplicateRows,
        ProgressPercent(job),
        job.CreatedDate,
        job.StartedAt,
        job.CompletedAt,
        job.FailureReason,
        uploadedBy);

    // A job that read its whole file is at 100%; an interrupted one shows how far it got (spec A-16).
    private static double ProgressPercent(ImportJob job)
    {
        if (job.Status is ImportStatus.Completed or ImportStatus.PartiallyCompleted && job.FailureReason is null)
        {
            return 100;
        }

        return job.TotalRows == 0 ? 0 : Math.Min(100, Math.Round(job.ProcessedRows * 100.0 / job.TotalRows, 1));
    }
}
