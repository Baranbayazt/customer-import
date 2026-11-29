using CustomerImport.Api.Http;
using CustomerImport.Application.Contracts;
using CustomerImport.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace CustomerImport.Api.Controllers;

[ApiController]
[Route("api/v1/imports")]
[Produces("application/json")]
public sealed class ImportsController(ImportUploadService uploads, ImportQueryService queries) : ControllerBase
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
        var user = User.ToUserContext();
        var accepted = await MultipartFileReader.ReadSingleFileAsync(
            Request,
            (content, fileName) => uploads.UploadAsync(new ImportUpload(content, fileName), user, cancellationToken),
            cancellationToken);
        return AcceptedAtAction(nameof(Get), new { id = accepted.Id }, accepted);
    }

    /// <summary>Status, counters and progress of one import.</summary>
    /// <param name="id">Import job id returned by the upload.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ImportJobResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ImportJobResponse> Get(Guid id, CancellationToken cancellationToken) =>
        queries.GetAsync(id, User.ToUserContext(), cancellationToken);
}
