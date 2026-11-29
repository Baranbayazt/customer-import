namespace CustomerImport.Domain.Imports;

public enum ImportStatus
{
    Pending,
    Processing,
    Completed,
    PartiallyCompleted,
    Failed,
}

public static class ImportStatusExtensions
{
    public static bool IsFinal(this ImportStatus status) =>
        status is ImportStatus.Completed or ImportStatus.PartiallyCompleted or ImportStatus.Failed;
}
