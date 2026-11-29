using CustomerImport.Api.Http;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Contracts;
using CustomerImport.Application.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CustomerImport.Api.Controllers;

[ApiController]
[Route("api/v1/imports/{id:guid}/errors")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)] // rows carry personal data
public sealed class ImportErrorsController(ImportErrorReportService reports, IErrorReportWriter reportWriter, ILogger<ImportErrorsController> logger) : ControllerBase
{
    /// <summary>Rows that were not imported, with line number and every reason. Keyset paging.</summary>
    /// <param name="id">Import job id.</param>
    /// <param name="afterRow">Return rows after this line number (use nextAfterRow of the previous page).</param>
    /// <param name="limit">1–500.</param>
    /// <param name="errorType">Validation or Duplicate.</param>
    [HttpGet]
    [Produces("application/json")]
    [ProducesResponseType<ErrorPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ErrorPageResponse> List(
        Guid id,
        [FromQuery] int afterRow = 0,
        [FromQuery] int limit = 100,
        [FromQuery] string? errorType = null,
        CancellationToken cancellationToken = default) =>
        reports.ListAsync(id, new ErrorListQuery(afterRow, limit, errorType), User.ToUserContext(), cancellationToken);

    /// <summary>The full error report as CSV, streamed (UTF-8 with BOM, safe to open in Excel).</summary>
    /// <param name="id">Import job id.</param>
    [HttpGet("export")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task Export(Guid id, CancellationToken cancellationToken)
    {
        // Ownership is checked before the first byte is written, so a 404 is still possible.
        var export = await reports.GetExportAsync(id, User.ToUserContext(), cancellationToken);

        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = export.FileName }.ToString();
        try
        {
            await reportWriter.WriteAsync(Response.Body, export.Rows, cancellationToken);
        }
        catch (Exception) when (!Response.HasStarted)
        {
            // Nothing was sent: the global handler writes a problem response, which is not an attachment.
            Response.Headers.ContentDisposition = default;
            throw;
        }
        catch (Exception exception) when (Response.HasStarted && !cancellationToken.IsCancellationRequested)
        {
            // Status and part of the file are already sent; aborting makes the client see a failed
            // download instead of a truncated report that looks complete.
            logger.LogError(exception, "Error report export failed mid-stream");
            HttpContext.Abort();
        }
    }
}
