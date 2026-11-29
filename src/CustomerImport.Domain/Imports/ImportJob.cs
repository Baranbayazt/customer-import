using CustomerImport.Domain.Common;

namespace CustomerImport.Domain.Imports;

/// <summary>
/// One uploaded file and its processing state. The row doubles as the queue entry, so status and
/// counters are advanced with set-based SQL in the infrastructure layer, not through this entity.
/// </summary>
public sealed class ImportJob : BaseEntity
{
    private ImportJob()
    {
    }

    public Guid Id { get; private set; }

    public string ReferenceNo { get; private set; } = string.Empty;

    public string OriginalFileName { get; private set; } = string.Empty;

    public string StoredFileName { get; private set; } = string.Empty;

    public long FileSizeBytes { get; private set; }

    public char Delimiter { get; private set; }

    public ImportStatus Status { get; private set; }

    public int TotalRows { get; private set; }

    public int ProcessedRows { get; private set; }

    public int SuccessRows { get; private set; }

    public int InvalidRows { get; private set; }

    public int DuplicateRows { get; private set; }

    public int LastCommittedRow { get; private set; }

    public string? FailureReason { get; private set; }

    public Guid UploadedBy { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public static ImportJob Create(
        string referenceNo,
        string originalFileName,
        string storedFileName,
        long fileSizeBytes,
        char delimiter,
        int totalRows,
        Guid uploadedBy,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(referenceNo);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(storedFileName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fileSizeBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(totalRows);

        return new ImportJob
        {
            Id = Guid.CreateVersion7(now),
            ReferenceNo = referenceNo,
            OriginalFileName = originalFileName,
            StoredFileName = storedFileName,
            FileSizeBytes = fileSizeBytes,
            Delimiter = delimiter,
            Status = ImportStatus.Pending,
            TotalRows = totalRows,
            UploadedBy = uploadedBy,
            CreatedDate = now,
            ModifiedDate = now,
            IsActive = true,
        };
    }
}
