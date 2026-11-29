using System.Runtime.CompilerServices;
using CustomerImport.Application.Contracts;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;
using CustomerImport.Domain.Users;
using NSubstitute;

namespace CustomerImport.UnitTests.Application.Services;

public class ImportErrorReportServiceTests
{
    private static readonly UserContext Operator = new(Guid.NewGuid(), UserRole.Operator);
    private readonly IImportJobRepository _jobs = Substitute.For<IImportJobRepository>();
    private readonly IImportRowErrorRepository _errors = Substitute.For<IImportRowErrorRepository>();
    private readonly ImportErrorReportService _sut;
    private readonly ImportJob _job = ImportJob.Create("IMP-20261129-000007", "a.csv", "s.csv", 1, ',', 1, Guid.NewGuid(), DateTimeOffset.UtcNow);

    public ImportErrorReportServiceTests()
    {
        _jobs.FindAsync(_job.Id, Operator.UserId, Arg.Any<CancellationToken>()).Returns(_job);
        _sut = new ImportErrorReportService(_jobs, _errors);
    }

    private static ImportRowError Error(int row)
    {
        var error = (ImportRowError)RuntimeHelpers.GetUninitializedObject(typeof(ImportRowError));
        typeof(ImportRowError).GetProperty(nameof(ImportRowError.RowNumber))!.SetValue(error, row);
        typeof(ImportRowError).GetProperty(nameof(ImportRowError.ErrorType))!.SetValue(error, ImportErrorType.Validation);
        typeof(ImportRowError).GetProperty(nameof(ImportRowError.ErrorCodes))!.SetValue(error, new[] { "INVALID_EMAIL" });
        typeof(ImportRowError).GetProperty(nameof(ImportRowError.ErrorMessage))!.SetValue(error, "E-posta adresi geçersiz.");
        typeof(ImportRowError).GetProperty(nameof(ImportRowError.RawLine))!.SetValue(error, $"C{row},Ayşe,12345678950");
        return error;
    }

    [Fact]
    public async Task Page_reads_one_extra_row_to_know_whether_more_exist()
    {
        _errors.ListPageAsync(_job.Id, 10, 3, null, Arg.Any<CancellationToken>()).Returns([Error(11), Error(12), Error(13)]);

        var page = await _sut.ListAsync(_job.Id, new ErrorListQuery(AfterRow: 10, Limit: 2), Operator, CancellationToken.None);

        page.Items.Select(i => i.RowNumber).ShouldBe([11, 12]);
        page.HasMore.ShouldBeTrue();
        page.NextAfterRow.ShouldBe(12);
    }

    [Fact]
    public async Task Last_page_has_no_more_and_items_keep_the_raw_line_unmasked()
    {
        _errors.ListPageAsync(_job.Id, 0, 101, ImportErrorType.Validation, Arg.Any<CancellationToken>()).Returns([Error(2)]);

        var page = await _sut.ListAsync(_job.Id, new ErrorListQuery(ErrorType: "Validation"), Operator, CancellationToken.None);

        page.HasMore.ShouldBeFalse();
        page.NextAfterRow.ShouldBe(2);
        var item = page.Items.ShouldHaveSingleItem();
        (item.RowNumber, item.ErrorType, item.ErrorMessage, item.RawLine).ShouldBe((2, "Validation", "E-posta adresi geçersiz.", "C2,Ayşe,12345678950"));
        item.ErrorCodes.ShouldBe(["INVALID_EMAIL"]);
    }

    [Fact]
    public async Task Empty_page_has_no_cursor()
    {
        _errors.ListPageAsync(_job.Id, 0, 101, null, Arg.Any<CancellationToken>()).Returns([]);

        var page = await _sut.ListAsync(_job.Id, new ErrorListQuery(), Operator, CancellationToken.None);

        page.Items.ShouldBeEmpty();
        page.NextAfterRow.ShouldBeNull();
    }

    [Theory]
    [InlineData(-1, 100, null)]
    [InlineData(0, 0, null)]
    [InlineData(0, 501, null)]
    [InlineData(0, 100, "Other")]
    [InlineData(0, 100, "Validation,Duplicate")]
    public async Task Invalid_parameters_are_rejected(int afterRow, int limit, string? errorType)
    {
        var ex = await Should.ThrowAsync<ValidationFailedException>(() =>
            _sut.ListAsync(_job.Id, new ErrorListQuery(afterRow, limit, errorType), Operator, CancellationToken.None));

        ex.Code.ShouldBe(ErrorCodes.InvalidRequest);
    }

    [Fact]
    public async Task Someone_elses_job_is_not_found_for_listing_and_export()
    {
        var other = new UserContext(Guid.NewGuid(), UserRole.Operator);

        await Should.ThrowAsync<NotFoundException>(() => _sut.ListAsync(_job.Id, new ErrorListQuery(), other, CancellationToken.None));
        await Should.ThrowAsync<NotFoundException>(() => _sut.GetExportAsync(_job.Id, other, CancellationToken.None));
    }

    [Fact]
    public async Task Export_is_named_after_the_reference_number_and_streams_all_errors()
    {
        var rows = AsyncEnumerable.Empty<ImportRowError>();
        _errors.StreamAsync(_job.Id, Arg.Any<CancellationToken>()).Returns(rows);
        typeof(ImportJob).GetProperty(nameof(ImportJob.Status))!.SetValue(_job, ImportStatus.PartiallyCompleted); // only finished jobs export

        var export = await _sut.GetExportAsync(_job.Id, Operator, CancellationToken.None);

        export.FileName.ShouldBe("IMP-20261129-000007-hatalar.csv");
        export.Rows.ShouldBeSameAs(rows);
    }

    [Fact]
    public async Task Export_of_an_unfinished_job_is_a_conflict()
    {
        await Should.ThrowAsync<ImportNotFinishedException>(() => _sut.GetExportAsync(_job.Id, Operator, CancellationToken.None));
    }
}
