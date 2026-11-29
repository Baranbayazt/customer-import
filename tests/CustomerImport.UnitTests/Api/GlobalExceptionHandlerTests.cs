using System.Text.Json;
using CustomerImport.Api.Http;
using CustomerImport.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomerImport.UnitTests.Api;

public class GlobalExceptionHandlerTests
{
    private static async Task<(int Status, JsonElement Body)> Handle(Exception exception)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(), NullLogger<GlobalExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        handled.ShouldBeTrue();
        context.Response.Body.Position = 0;
        var body = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, body.RootElement);
    }

    public static TheoryData<Exception, int, string> Mappings => new()
    {
        { new AuthenticationFailedException(ErrorCodes.InvalidCredentials, "x"), 401, ErrorCodes.InvalidCredentials },
        { new NotFoundException("İşlem bulunamadı."), 404, ErrorCodes.NotFound },
        { new ValidationFailedException(ErrorCodes.FileEmpty, "Dosya boş."), 400, ErrorCodes.FileEmpty },
        { new ImportNotFinishedException(), 409, ErrorCodes.ImportNotFinished },
        { new FileTooLargeException(300), 413, ErrorCodes.FileTooLarge },
        { new BadHttpRequestException("too large", StatusCodes.Status413PayloadTooLarge), 413, ErrorCodes.FileTooLarge },
        { new BadHttpRequestException("bad", StatusCodes.Status400BadRequest), 400, ErrorCodes.InvalidRequest },
    };

    [Theory]
    [MemberData(nameof(Mappings))]
    public async Task Known_exceptions_map_to_status_and_stable_code(Exception exception, int status, string code)
    {
        var (actualStatus, body) = await Handle(exception);

        actualStatus.ShouldBe(status);
        body.GetProperty("status").GetInt32().ShouldBe(status);
        body.GetProperty("code").GetString().ShouldBe(code);
        body.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("type").GetString().ShouldStartWith("/errors/");
    }

    [Fact]
    public async Task Domain_exception_message_becomes_detail()
    {
        var (_, body) = await Handle(new NotFoundException("İşlem bulunamadı."));

        body.GetProperty("detail").GetString().ShouldBe("İşlem bulunamadı.");
    }

    [Fact]
    public async Task Validation_extensions_are_written_to_the_body()
    {
        var exception = new ValidationFailedException(
            ErrorCodes.HeaderInvalid, "Zorunlu sütunlar eksik: Email",
            new Dictionary<string, object?> { ["missingColumns"] = new[] { "Email" } });

        var (_, body) = await Handle(exception);

        body.GetProperty("missingColumns")[0].GetString().ShouldBe("Email");
    }

    [Fact]
    public async Task Client_disconnect_is_not_treated_as_a_server_error()
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var context = new DefaultHttpContext { RequestServices = services, RequestAborted = aborted.Token };
        context.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(), NullLogger<GlobalExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, new OperationCanceledException(), CancellationToken.None);

        handled.ShouldBeTrue();
        context.Response.StatusCode.ShouldBe(499);
        context.Response.Body.Length.ShouldBe(0);
    }

    [Fact]
    public async Task Unexpected_exception_returns_500_without_leaking_details()
    {
        var (status, body) = await Handle(new InvalidOperationException("SELECT secret FROM users"));

        status.ShouldBe(500);
        body.GetProperty("code").GetString().ShouldBe(ErrorCodes.InternalError);
        body.GetRawText().ShouldNotContain("SELECT");
        body.GetRawText().ShouldNotContain("InvalidOperationException");
    }
}
