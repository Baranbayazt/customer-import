namespace CustomerImport.Domain.Imports;

/// <summary>
/// Final status is decided by how many rows reached the customer table (research K-12):
/// all of them, some of them, or none.
/// </summary>
public static class ImportOutcome
{
    public static ImportStatus Decide(int totalRows, int successRows) => successRows switch
    {
        <= 0 => ImportStatus.Failed,
        _ when successRows >= totalRows => ImportStatus.Completed,
        _ => ImportStatus.PartiallyCompleted,
    };
}
