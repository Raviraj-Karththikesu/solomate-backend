using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
using Solo_Mate_backend.Services.ServiceProviders;

namespace Solo_Mate_backend.Controllers.ServiceProviders;

/// <summary>
/// Provider evidence and listing media (Task 08 section 09: POST /provider/documents,
/// POST/DELETE /provider/listings/{id}/media). Read endpoints expose metadata only;
/// storage keys and file bytes are never returned.
/// </summary>
[NonController]
[ProviderOperationExceptionFilter]
[ApiController]
[Authorize(Roles = "SERVICE_PROVIDER")]
[Route("api/v1/provider")]
public sealed class ProviderAssetsController(
    IProviderDocumentService documents,
    IProviderMediaService media,
    IProviderAssetService assets) : ControllerBase
{
    [HttpGet("documents")]
    public async Task<ActionResult<IReadOnlyList<ProviderDocumentDto>>> GetOwnDocuments(CancellationToken cancellationToken) =>
        Ok(await documents.GetOwnDocumentsAsync(UserId(), cancellationToken));

    [HttpPost("documents")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ProviderDocumentMutationResponse>> UploadDocument([FromForm] ProviderDocumentUploadForm form,
        CancellationToken cancellationToken)
    {
        var file = form.File ?? throw new ProviderOperationException(ProviderOperationError.InvalidInput, "A file is required.");
        await using var stream = file.OpenReadStream();
        var result = await assets.AddDocumentAsync(UserId(), form.ExpectedVersion ?? string.Empty, form.DocumentType ?? string.Empty,
            form.ExpiresAt, new ProviderUpload(file.FileName, file.ContentType, file.Length, stream), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("listings/{listingId:guid}/media")]
    public async Task<ActionResult<IReadOnlyList<ListingMediaDto>>> GetListingMedia(Guid listingId, CancellationToken cancellationToken) =>
        Ok(await media.GetOwnListingMediaAsync(UserId(), listingId, cancellationToken));

    [HttpPost("listings/{listingId:guid}/media")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ProviderMediaMutationResponse>> UploadListingMedia(Guid listingId,
        [FromForm] ProviderMediaUploadForm form, CancellationToken cancellationToken)
    {
        var file = form.File ?? throw new ProviderOperationException(ProviderOperationError.InvalidInput, "A file is required.");
        await using var stream = file.OpenReadStream();
        var result = await assets.AddListingMediaAsync(UserId(), listingId, form.ExpectedVersion ?? string.Empty,
            new ProviderUpload(file.FileName, file.ContentType, file.Length, stream), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpDelete("listings/{listingId:guid}/media/{mediaId:guid}")]
    public async Task<ActionResult<ProviderListingVersionResponse>> RemoveListingMedia(Guid listingId, Guid mediaId,
        [FromQuery] string? expectedVersion, CancellationToken cancellationToken) =>
        Ok(await assets.RemoveListingMediaAsync(UserId(), listingId, mediaId, expectedVersion ?? string.Empty, cancellationToken));

    private Guid UserId()
    {
        var subjects = User.FindAll("sub").ToArray();
        return subjects.Length == 1 && Guid.TryParse(subjects[0].Value, out var id) && id != Guid.Empty
            ? id
            : throw new ProviderOperationException(ProviderOperationError.Unauthenticated, "An authenticated account is required.");
    }
}

public sealed class ProviderMediaUploadForm
{
    public IFormFile? File { get; init; }
    public string? ExpectedVersion { get; init; }
}

public sealed class ProviderDocumentUploadForm
{
    public IFormFile? File { get; init; }
    public string? DocumentType { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
    public string? ExpectedVersion { get; init; }
}
