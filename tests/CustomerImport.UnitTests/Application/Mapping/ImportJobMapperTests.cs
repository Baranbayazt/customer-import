using CustomerImport.Application.Mapping;
using CustomerImport.Domain.Imports;

namespace CustomerImport.UnitTests.Application.Mapping;

public class ImportJobMapperTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    private static ImportJob Job(ImportStatus status, int total, int processed, string? reason = null)
    {
        var job = ImportJob.Create("IMP-20261129-000001", "musteri.csv", "s.csv", 2048, ';', total, Guid.NewGuid(), Now);
        Set(job, nameof(ImportJob.Status), status);
        Set(job, nameof(ImportJob.ProcessedRows), processed);
        Set(job, nameof(ImportJob.SuccessRows), processed);
        Set(job, nameof(ImportJob.FailureReason), reason);
        return job;
    }

    private static void Set(ImportJob job, string property, object? value) =>
        typeof(ImportJob).GetProperty(property)!.SetValue(job, value);

    [Fact]
    public void Response_carries_every_tracked_field()
    {
        var job = Job(ImportStatus.Processing, 1000, 415);
        Set(job, nameof(ImportJob.InvalidRows), 3);
        Set(job, nameof(ImportJob.DuplicateRows), 4);
        Set(job, nameof(ImportJob.StartedAt), Now.AddSeconds(1));

        var response = ImportJobMapper.ToResponse(job);

        response.Id.ShouldBe(job.Id);
        response.ReferenceNo.ShouldBe("IMP-20261129-000001");
        response.FileName.ShouldBe("musteri.csv");
        response.FileSizeBytes.ShouldBe(2048);
        response.Status.ShouldBe("Processing");
        response.TotalRows.ShouldBe(1000);
        response.ProcessedRows.ShouldBe(415);
        response.SuccessRows.ShouldBe(415);
        response.InvalidRows.ShouldBe(3);
        response.DuplicateRows.ShouldBe(4);
        response.ProgressPercent.ShouldBe(41.5);
        response.CreatedAt.ShouldBe(Now);
        response.StartedAt.ShouldBe(Now.AddSeconds(1));
        response.CompletedAt.ShouldBeNull();
        response.FailureReason.ShouldBeNull();
        response.UploadedBy.ShouldBeNull();
    }

    [Fact]
    public void Uploader_name_is_carried_when_given()
    {
        ImportJobMapper.ToResponse(Job(ImportStatus.Completed, 1, 1), "user1").UploadedBy.ShouldBe("user1");
    }

    [Theory]
    [InlineData(ImportStatus.Pending, 100, 0, null, 0)]
    [InlineData(ImportStatus.Processing, 3, 1, null, 33.3)]
    [InlineData(ImportStatus.Processing, 0, 0, null, 0)]
    [InlineData(ImportStatus.Processing, 2, 3, null, 100)] // estimate exceeded by quoted newlines
    [InlineData(ImportStatus.Completed, 10, 10, null, 100)]
    [InlineData(ImportStatus.Failed, 10, 10, "Hiç satır aktarılamadı.", 100)]
    [InlineData(ImportStatus.PartiallyCompleted, 10, 4, "Dosya okunamadı.", 40)]
    public void Progress_is_processed_over_total_and_capped(ImportStatus status, int total, int processed, string? reason, double expected)
    {
        ImportJobMapper.ToResponse(Job(status, total, processed, reason)).ProgressPercent.ShouldBe(expected);
    }

    [Fact]
    public void Accepted_response_has_the_upload_fields()
    {
        var job = Job(ImportStatus.Pending, 10, 0);

        var accepted = ImportJobMapper.ToAccepted(job);

        accepted.Id.ShouldBe(job.Id);
        accepted.ReferenceNo.ShouldBe(job.ReferenceNo);
        accepted.TotalRows.ShouldBe(10);
        accepted.Status.ShouldBe("Pending");
        accepted.FileSizeBytes.ShouldBe(2048);
        accepted.CreatedAt.ShouldBe(Now);
    }
}
