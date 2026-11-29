using System.Text;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Contracts;
using CustomerImport.Application.Options;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;
using CustomerImport.Domain.Users;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CustomerImport.UnitTests.Application.Services;

public class ImportUploadServiceTests
{
    private const string Header = "Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date\n";
    private static readonly UserContext Operator = new(Guid.NewGuid(), UserRole.Operator);

    private readonly IFileStorage _storage = Substitute.For<IFileStorage>();
    private readonly ICsvHeaderInspector _inspector = Substitute.For<ICsvHeaderInspector>();
    private readonly IImportJobRepository _jobs = Substitute.For<IImportJobRepository>();
    private readonly IImportJobSignal _signal = Substitute.For<IImportJobSignal>();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));
    private readonly ImportOptions _options = new() { MaxRows = 3, MaxFileSizeBytes = 200_000 };
    private readonly ImportUploadService _sut;

    public ImportUploadServiceTests()
    {
        _storage.SaveTempAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            await call.Arg<Stream>().CopyToAsync(Stream.Null);
            return "tmp/upload";
        });
        _storage.OpenRead("tmp/upload").Returns(_ => new MemoryStream());
        _inspector.InspectAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>()).Returns(new HeaderInspection(',', []));
        _jobs.NextReferenceSequenceAsync(Arg.Any<CancellationToken>()).Returns(42L);
        _sut = new ImportUploadService(
            _storage, _inspector, _jobs, _signal, Microsoft.Extensions.Options.Options.Create(_options), _clock,
            NullLogger<ImportUploadService>.Instance);
    }

    private Task<ImportAcceptedResponse> Upload(string content, string fileName = "musteriler.csv") =>
        _sut.UploadAsync(new ImportUpload(new MemoryStream(Encoding.UTF8.GetBytes(content)), fileName), Operator, CancellationToken.None);

    private async Task ShouldReject(Task upload, string code)
    {
        var ex = await Should.ThrowAsync<ValidationFailedException>(upload);
        ex.Code.ShouldBe(code);
        await _jobs.DidNotReceive().AddAsync(Arg.Any<ImportJob>(), Arg.Any<CancellationToken>());
        _signal.DidNotReceive().Notify();
    }

    [Fact]
    public async Task Valid_file_creates_a_pending_job_after_moving_the_file_and_wakes_a_worker()
    {
        var response = await Upload(Header + "a\nb\n");

        response.ReferenceNo.ShouldBe("IMP-20261129-000042");
        response.Status.ShouldBe("Pending");
        response.TotalRows.ShouldBe(2);
        response.FileName.ShouldBe("musteriler.csv");
        Received.InOrder(() =>
        {
            _storage.PromoteAsync("tmp/upload", Arg.Is<string>(n => n.EndsWith(".csv")), Arg.Any<CancellationToken>());
            _jobs.AddAsync(Arg.Is<ImportJob>(j => j.UploadedBy == Operator.UserId && j.Delimiter == ','), Arg.Any<CancellationToken>());
            _signal.Notify();
        });
    }

    [Fact]
    public async Task Path_parts_of_the_client_file_name_are_dropped()
    {
        var response = await Upload(Header + "a\n", "../../etc/musteri.csv");

        response.FileName.ShouldBe("musteri.csv");
    }

    [Fact]
    public async Task Non_csv_extension_is_rejected_before_anything_is_stored()
    {
        await ShouldReject(Upload(Header + "a\n", "musteriler.xlsx"), ErrorCodes.FileNotCsv);
        await _storage.DidNotReceive().SaveTempAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Binary_content_is_rejected_and_the_temp_file_removed()
    {
        await ShouldReject(Upload(Header + "a\0b\n"), ErrorCodes.FileNotCsv);
        await _storage.Received(1).DeleteAsync("tmp/upload", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData(Header)]
    public async Task Empty_or_header_only_file_is_rejected(string content)
    {
        await ShouldReject(Upload(content), ErrorCodes.FileEmpty);
        await _storage.Received(1).DeleteAsync("tmp/upload", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Missing_columns_are_reported()
    {
        _inspector.InspectAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(new HeaderInspection(',', ["National ID", "Birth Date"]));

        var ex = await Should.ThrowAsync<ValidationFailedException>(() => Upload("x\na\n"));

        ex.Code.ShouldBe(ErrorCodes.HeaderInvalid);
        ex.Message.ShouldBe("Zorunlu sütunlar eksik: National ID, Birth Date");
        ex.Extensions["missingColumns"].ShouldBe(new[] { "National ID", "Birth Date" });
    }

    [Fact]
    public async Task Windows_path_in_the_file_name_keeps_only_the_base_name()
    {
        var response = await Upload(Header + "a\n", @"C:\fakepath\musteri.csv");

        response.FileName.ShouldBe("musteri.csv");
    }

    [Fact]
    public async Task Exactly_the_row_limit_is_accepted()
    {
        await Upload(Header + "a\nb\nc\n");
    }

    [Fact]
    public async Task More_rows_than_allowed_is_rejected()
    {
        await ShouldReject(Upload(Header + "a\nb\nc\nd\n"), ErrorCodes.TooManyRows);
    }

    [Theory]
    [InlineData("a\rb\n")]
    public async Task Bare_carriage_returns_are_rejected(string body)
    {
        await ShouldReject(Upload(Header + body), ErrorCodes.FileNotCsv);
    }

    [Fact]
    public async Task Overlong_lines_are_rejected_before_the_header_is_read()
    {
        await ShouldReject(Upload(new string('x', 70_000) + "\n"), ErrorCodes.FileNotCsv);
        await _inspector.DidNotReceive().InspectAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cleanup_failure_does_not_hide_the_original_error()
    {
        _storage.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("disk"));

        await ShouldReject(Upload(""), ErrorCodes.FileEmpty);
    }

    [Fact]
    public async Task Stored_file_is_removed_when_the_job_cannot_be_saved()
    {
        _jobs.AddAsync(Arg.Any<ImportJob>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("db down"));

        await Should.ThrowAsync<InvalidOperationException>(() => Upload(Header + "a\n"));

        await _storage.Received(1).DeleteAsync(Arg.Is<string>(n => n.EndsWith(".csv")), Arg.Any<CancellationToken>());
        _signal.DidNotReceive().Notify();
    }
}
