using CustomerImport.Api.Http;
using CustomerImport.Application.Contracts;
using CustomerImport.Application.Options;
using CustomerImport.Application.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CustomerImport.Api.Controllers;

[ApiController]
[Route("api/v1/imports")]
[Produces("application/json")]
public sealed class ImportsController(ImportUploadService uploads, ImportQueryService queries, IOptions<ImportOptions> options) : ControllerBase
{
    /// <summary>Uploads a customer CSV (multipart field "file"); processing continues in the background.</summary>
    /// <response code="202">Accepted; poll the Location URL for progress.</response>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [DisableFormValueModelBinding]
    [ProducesResponseType<ImportAcceptedResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<IActionResult> Upload(CancellationToken cancellationToken)
    {
        RequestBodyLimit.Allow(HttpContext, options.Value.MaxFileSizeBytes);
        var user = User.ToUserContext();
        var accepted = await MultipartFileReader.ReadSingleFileAsync(
            Request,
            (content, fileName) => uploads.UploadAsync(new ImportUpload(content, fileName), user, cancellationToken),
            cancellationToken);
        // Url.Action gives a path, not an absolute URL built from the client's Host header.
        return Accepted(Url.Action(nameof(Get), new { id = accepted.Id }), accepted);
    }

    /// <summary>Uploads of the caller (all uploads for admins), newest first by default.</summary>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">1–100.</param>
    /// <param name="status">Pending, Processing, Completed, PartiallyCompleted or Failed.</param>
    /// <param name="from">Uploaded at or after this instant.</param>
    /// <param name="to">Uploaded at or before this instant.</param>
    /// <param name="sort">createdAt or -createdAt.</param>
    [HttpGet]
    [ProducesResponseType<PagedResponse<ImportJobResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public Task<PagedResponse<ImportJobResponse>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] string sort = "-createdAt",
        CancellationToken cancellationToken = default) =>
        queries.ListAsync(new ImportListQuery(page, pageSize, status, from, to, sort), User.ToUserContext(), cancellationToken);

    /// <summary>Status, counters and progress of one import.</summary>
    /// <param name="id">Import job id returned by the upload.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ImportJobResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ImportJobResponse> Get(Guid id, CancellationToken cancellationToken) =>
        queries.GetAsync(id, User.ToUserContext(), cancellationToken);

    /// <summary>Outcome of a finished import: counters, duration and how often each error code occurred.</summary>
    /// <param name="id">Import job id.</param>
    [HttpGet("{id:guid}/summary")]
    [ProducesResponseType<ImportSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<ImportSummaryResponse> Summary(Guid id, CancellationToken cancellationToken) =>
        queries.GetSummaryAsync(id, User.ToUserContext(), cancellationToken);
}
