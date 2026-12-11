using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

[NonController, ApiController, AdminError]
[Route("api/v1/admin/listings")]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminListingsController(IAdminListingService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AdminListingDto>> List([FromQuery] AdminListingQuery query, CancellationToken ct) =>
        service.ListAsync(User, query, ct);

    [HttpPost("{id:guid}/review")]
    public Task<AdminListingDto> Review(Guid id, [FromBody] AdminListingReviewRequest request, CancellationToken ct) =>
        service.ReviewAsync(User, id, request, ct);

    [HttpPost("{id:guid}/status")]
    public Task<AdminListingDto> SetStatus(Guid id, [FromBody] AdminListingStatusRequest request, CancellationToken ct) =>
        service.SetStatusAsync(User, id, request, ct);

    [HttpPut("{id:guid}")]
    public Task<AdminListingDto> Update(Guid id, [FromBody] AdminListingUpdateRequest request, CancellationToken ct) =>
        service.UpdateAsync(User, id, request, ct);

    /// <summary>A listing's image for the reviewer (pending listings are not public yet).</summary>
    [HttpGet("{id:guid}/media/{mediaId:guid}")]
    public async Task<IActionResult> Media(Guid id, Guid mediaId, [FromServices] IServiceProvider services, CancellationToken ct)
    {
        var media = await service.GetMediaAsync(User, id, mediaId, ct);
        if (media is null) return NotFound();

        var reader = services.GetService<Solo_Mate_backend.Services.ServiceProviders.IProviderFileReader>();
        if (reader is null) return StatusCode(StatusCodes.Status503ServiceUnavailable);

        var stream = await reader.OpenReadAsync(media.Value.StorageKey, ct);
        if (stream is null) return NotFound();

        Response.Headers.CacheControl = "private, max-age=300";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(stream, media.Value.MediaType);
    }
}
