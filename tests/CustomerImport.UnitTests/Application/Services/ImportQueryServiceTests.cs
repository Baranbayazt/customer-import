using CustomerImport.Application.Contracts;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;
using CustomerImport.Domain.Users;
using NSubstitute;

namespace CustomerImport.UnitTests.Application.Services;

public class ImportQueryServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    private static readonly UserContext Operator = new(Guid.NewGuid(), UserRole.Operator);
    private static readonly UserContext Admin = new(Guid.NewGuid(), UserRole.Admin);
    private readonly IImportJobRepository _jobs = Substitute.For<IImportJobRepository>();
    private readonly IImportRowErrorRepository _errors = Substitute.For<IImportRowErrorRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ImportQueryService _sut;

    public ImportQueryServiceTests()
    {
        _jobs.ListAsync(Arg.Any<ImportJobFilter>(), Arg.Any<CancellationToken>()).Returns(new PagedResult<ImportJob>([], 0));
        _sut = new ImportQueryService(_jobs, _errors, _users);
    }

    private static ImportJob Job(ImportStatus status, DateTimeOffset? started = null, DateTimeOffset? completed = null, int processed = 0, Guid? uploadedBy = null)
    {
        var job = ImportJob.Create("IMP-20261129-000001", "a.csv", "s.csv", 1, ',', processed, uploadedBy ?? Guid.NewGuid(), Now);
        typeof(ImportJob).GetProperty(nameof(ImportJob.Status))!.SetValue(job, status);
        typeof(ImportJob).GetProperty(nameof(ImportJob.StartedAt))!.SetValue(job, started);
        typeof(ImportJob).GetProperty(nameof(ImportJob.CompletedAt))!.SetValue(job, completed);
        typeof(ImportJob).GetProperty(nameof(ImportJob.ProcessedRows))!.SetValue(job, processed);
        typeof(ImportJob).GetProperty(nameof(ImportJob.SuccessRows))!.SetValue(job, processed);
        return job;
    }

    [Fact]
    public async Task List_restricts_operators_to_their_own_jobs_and_maps_paging()
    {
        _jobs.ListAsync(Arg.Any<ImportJobFilter>(), Arg.Any<CancellationToken>()).Returns(new PagedResult<ImportJob>([Job(ImportStatus.Completed)], 41));

        var page = await _sut.ListAsync(new ImportListQuery(Page: 2, PageSize: 20, Status: "partiallycompleted", Sort: "createdAt"), Operator, CancellationToken.None);

        await _jobs.Received(1).ListAsync(
            new ImportJobFilter(Operator.UserId, ImportStatus.PartiallyCompleted, null, null, Descending: false, Page: 2, PageSize: 20),
            Arg.Any<CancellationToken>());
        page.Page.ShouldBe(2);
        page.PageSize.ShouldBe(20);
        page.TotalItems.ShouldBe(41);
        page.TotalPages.ShouldBe(3);
        page.Items.ShouldHaveSingleItem().Status.ShouldBe("Completed");
    }

    [Fact]
    public async Task Admin_lists_everyone_newest_first_by_default()
    {
        await _sut.ListAsync(new ImportListQuery(), Admin, CancellationToken.None);

        await _jobs.Received(1).ListAsync(new ImportJobFilter(null, null, null, null, true, 1, 20), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Admin_sees_who_uploaded_each_job()
    {
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();
        _jobs.ListAsync(Arg.Any<ImportJobFilter>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<ImportJob>([Job(ImportStatus.Completed, uploadedBy: user1), Job(ImportStatus.Failed, uploadedBy: user2), Job(ImportStatus.Pending, uploadedBy: user1)], 3));
        _users.GetUsernamesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [user1] = "user1", [user2] = "user2" });

        var page = await _sut.ListAsync(new ImportListQuery(), Admin, CancellationToken.None);

        page.Items.Select(i => i.UploadedBy).ShouldBe(["user1", "user2", "user1"]);
        await _users.Received(1).GetUsernamesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(user1) && ids.Contains(user2)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Operator_list_does_not_carry_the_uploader()
    {
        _jobs.ListAsync(Arg.Any<ImportJobFilter>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<ImportJob>([Job(ImportStatus.Completed, uploadedBy: Operator.UserId)], 1));

        var page = await _sut.ListAsync(new ImportListQuery(), Operator, CancellationToken.None);

        page.Items.ShouldHaveSingleItem().UploadedBy.ShouldBeNull();
        await _users.DidNotReceiveWithAnyArgs().GetUsernamesAsync(default!, default);
    }

    [Fact]
    public async Task Admin_detail_carries_the_uploader_and_operator_detail_does_not()
    {
        var job = Job(ImportStatus.Completed, uploadedBy: Operator.UserId);
        _jobs.FindAsync(job.Id, null, Arg.Any<CancellationToken>()).Returns(job);
        _jobs.FindAsync(job.Id, Operator.UserId, Arg.Any<CancellationToken>()).Returns(job);
        _users.GetUsernamesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [Operator.UserId] = "user1" });

        (await _sut.GetAsync(job.Id, Admin, CancellationToken.None)).UploadedBy.ShouldBe("user1");
        (await _sut.GetAsync(job.Id, Operator, CancellationToken.None)).UploadedBy.ShouldBeNull();
    }

    [Theory]
    [InlineData(0, 20, null, "-createdAt")]
    [InlineData(1, 0, null, "-createdAt")]
    [InlineData(1, 101, null, "-createdAt")]
    [InlineData(1, 20, "Done", "-createdAt")]
    [InlineData(1, 20, "1", "-createdAt")]
    [InlineData(1, 20, null, "fileName")]
    [InlineData(1, 20, "Processing,Completed", "-createdAt")]
    [InlineData(1, 20, " Completed ", "-createdAt")]
    [InlineData(30_000_000, 100, null, "-createdAt")]
    public async Task Invalid_list_parameters_are_rejected(int page, int pageSize, string? status, string sort)
    {
        var ex = await Should.ThrowAsync<ValidationFailedException>(() =>
            _sut.ListAsync(new ImportListQuery(page, pageSize, status, Sort: sort), Operator, CancellationToken.None));

        ex.Code.ShouldBe(ErrorCodes.InvalidRequest);
    }

    [Fact]
    public async Task Date_range_must_not_be_reversed()
    {
        await Should.ThrowAsync<ValidationFailedException>(() =>
            _sut.ListAsync(new ImportListQuery(From: Now, To: Now.AddDays(-1)), Operator, CancellationToken.None));
    }

    [Fact]
    public async Task Summary_of_an_unfinished_job_is_a_conflict()
    {
        var job = Job(ImportStatus.Processing);
        _jobs.FindAsync(job.Id, Operator.UserId, Arg.Any<CancellationToken>()).Returns(job);

        await Should.ThrowAsync<ImportNotFinishedException>(() => _sut.GetSummaryAsync(job.Id, Operator, CancellationToken.None));
    }

    [Fact]
    public async Task Summary_reports_duration_throughput_and_error_breakdown()
    {
        var job = Job(ImportStatus.Completed, Now, Now.AddSeconds(4), processed: 10_000);
        _jobs.FindAsync(job.Id, null, Arg.Any<CancellationToken>()).Returns(job);
        _errors.CountByCodeAsync(job.Id, Arg.Any<CancellationToken>()).Returns([new ErrorCodeCount("INVALID_EMAIL", 3)]);

        var summary = await _sut.GetSummaryAsync(job.Id, Admin, CancellationToken.None);

        summary.ReferenceNo.ShouldBe("IMP-20261129-000001");
        summary.Status.ShouldBe("Completed");
        summary.DurationSeconds.ShouldBe(4);
        summary.RowsPerSecond.ShouldBe(2_500);
        summary.ErrorBreakdown.ShouldBe([new ErrorCodeCountItem("INVALID_EMAIL", 3)]);
    }

    [Fact]
    public async Task Instant_job_does_not_divide_by_zero()
    {
        var job = Job(ImportStatus.Completed, Now, Now, processed: 5);
        _jobs.FindAsync(job.Id, null, Arg.Any<CancellationToken>()).Returns(job);
        _errors.CountByCodeAsync(job.Id, Arg.Any<CancellationToken>()).Returns([]);

        var summary = await _sut.GetSummaryAsync(job.Id, Admin, CancellationToken.None);

        summary.DurationSeconds.ShouldBe(0);
        summary.RowsPerSecond.ShouldBe(0);
    }

    [Fact]
    public async Task Missing_job_is_not_found()
    {
        await Should.ThrowAsync<NotFoundException>(() => _sut.GetSummaryAsync(Guid.NewGuid(), Operator, CancellationToken.None));
    }
}
