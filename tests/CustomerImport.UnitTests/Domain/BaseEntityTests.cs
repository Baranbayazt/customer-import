using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Users;

namespace CustomerImport.UnitTests.Domain;

public class BaseEntityTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void New_entity_is_active_and_modified_date_equals_created_date()
    {
        var user = User.Create("operator", "hash", UserRole.Operator, Now);

        user.CreatedDate.ShouldBe(Now);
        user.ModifiedDate.ShouldBe(Now);
        user.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Deactivate_marks_inactive_and_moves_modified_date()
    {
        var user = User.Create("operator", "hash", UserRole.Operator, Now);
        var later = Now.AddMinutes(5);

        user.Deactivate(later);

        user.IsActive.ShouldBeFalse();
        user.ModifiedDate.ShouldBe(later);
        user.CreatedDate.ShouldBe(Now);
    }

    [Fact]
    public void Import_job_starts_pending_with_zero_counters()
    {
        var uploader = Guid.CreateVersion7();

        var job = ImportJob.Create("IMP-20261129-000001", "musteriler.csv", "stored.csv", 1024, ',', 10, uploader, Now);

        job.Id.ShouldNotBe(Guid.Empty);
        job.Status.ShouldBe(ImportStatus.Pending);
        job.TotalRows.ShouldBe(10);
        job.ProcessedRows.ShouldBe(0);
        job.SuccessRows.ShouldBe(0);
        job.InvalidRows.ShouldBe(0);
        job.DuplicateRows.ShouldBe(0);
        job.LastCommittedRow.ShouldBe(0);
        job.StartedAt.ShouldBeNull();
        job.CompletedAt.ShouldBeNull();
        job.FailureReason.ShouldBeNull();
        job.UploadedBy.ShouldBe(uploader);
        job.CreatedDate.ShouldBe(Now);
        job.ModifiedDate.ShouldBe(Now);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Import_job_rejects_non_positive_file_size(long size)
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            ImportJob.Create("IMP-1", "a.csv", "s.csv", size, ',', 1, Guid.CreateVersion7(), Now));
    }

    [Fact]
    public void Import_job_rejects_negative_total_rows()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            ImportJob.Create("IMP-1", "a.csv", "s.csv", 1, ',', -1, Guid.CreateVersion7(), Now));
    }
}
