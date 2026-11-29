using System.ComponentModel.DataAnnotations;

namespace CustomerImport.Application.Options;

public sealed class ImportOptions
{
    public const string SectionName = "Import";

    /// <summary>Rows per transaction; also the most rows held in memory at once (research K-08).</summary>
    [Range(100, 100_000)]
    public int BatchSize { get; init; } = 5_000;

    /// <summary>
    /// A batch is also cut when its rows reach this size (UTF-16 text), so a file of very wide rows
    /// cannot hold BatchSize × 64 KB in memory at once.
    /// </summary>
    [Range(1_024, long.MaxValue)]
    public long MaxBatchBytes { get; init; } = 32L * 1024 * 1024;

    /// <summary>Files processed at the same time.</summary>
    [Range(1, 16)]
    public int WorkerCount { get; init; } = 3;

    [Range(1, long.MaxValue)]
    public long MaxFileSizeBytes { get; init; } = 300L * 1024 * 1024;

    [Range(1, int.MaxValue)]
    public int MaxRows { get; init; } = 1_000_000;

    /// <summary>
    /// First pause after a transient database error; it doubles on each repeat of the same job, up to
    /// 16 times this value.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "00:05:00")]
    public TimeSpan TransientBackoff { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Transient failures of one job in a row before it is ended with a reason.</summary>
    [Range(1, 1_000)]
    public int TransientRetryLimit { get; init; } = 10;

    /// <summary>Fallback polling when no upload signal arrives (e.g. jobs left by a restart).</summary>
    [Range(typeof(TimeSpan), "00:00:00.001", "1.00:00:00")]
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(5);
}
