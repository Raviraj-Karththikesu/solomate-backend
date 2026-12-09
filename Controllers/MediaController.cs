using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.Media;

namespace Solo_Mate_backend.Controllers;

/// <summary>
/// Profile pictures (travelers) and place photos (administrators upload, everyone reads).
/// </summary>
[ApiController]
[Route("api/v1")]
public sealed class MediaController(IMediaService media) : ControllerBase
{
    // ---- Profile picture -----------------------------------------------------

    [HttpPut("me/profile/photo")]
    [HttpPost("me/profile/photo")]
    [Authorize(Roles = AuthConstants.Roles.Traveler)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageFileRules.MaxBytes + 64 * 1024)]
    public Task<IActionResult> SetProfilePhoto([FromForm] PhotoUploadForm form, CancellationToken ct) =>
        Run(async () =>
        {
            await using var stream = RequireFile(form).OpenReadStream();
            var url = await media.SetProfilePhotoAsync(UserId(), stream, ct);
            return Ok(new { photoUrl = url });
        });

    // DELETE me/profile/photo belongs to HomeProfileSettingsController (profile avatar), so this
    // removal of the uploaded media photo has its own path; two actions on one route are ambiguous.
    [HttpDelete("me/profile/photo/upload")]
    [Authorize(Roles = AuthConstants.Roles.Traveler)]
    public Task<IActionResult> RemoveProfilePhoto(CancellationToken ct) =>
        Run(async () =>
        {
            await media.RemoveProfilePhotoAsync(UserId(), ct);
            return NoContent();
        });

    /// <summary>Any signed-in user may see a traveler's profile picture (Connect Me, chat).</summary>
    [HttpGet("users/{userId:guid}/photo")]
    [Authorize]
    public Task<IActionResult> GetProfilePhoto(Guid userId, CancellationToken ct) =>
        Run(async () => Serve(await media.OpenProfilePhotoAsync(userId, ct), "private, max-age=300"));

    // ---- Place photos ----------------------------------------------------------

    /// <summary>Place photos are public catalogue content, like the place itself.</summary>
    [HttpGet("attractions/{attractionId:guid}/photos/{mediaId:guid}")]
    [AllowAnonymous]
    public Task<IActionResult> GetPlacePhoto(Guid attractionId, Guid mediaId, CancellationToken ct) =>
        Run(async () => Serve(await media.OpenPlacePhotoAsync(attractionId, mediaId, ct), "public, max-age=3600"));

    [HttpGet("admin/places/{attractionId:guid}/photos")]
    [Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
    public Task<IActionResult> ListPlacePhotos(Guid attractionId, CancellationToken ct) =>
        Run(async () => Ok(await media.ListPlacePhotosAsync(attractionId, ct)));

    [HttpPost("admin/places/{attractionId:guid}/photos")]
    [Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ImageFileRules.MaxBytes + 64 * 1024)]
    public Task<IActionResult> AddPlacePhoto(Guid attractionId, [FromForm] PhotoUploadForm form, CancellationToken ct) =>
        Run(async () =>
        {
            await using var stream = RequireFile(form).OpenReadStream();
            var photo = await media.AddPlacePhotoAsync(attractionId, stream, ct);
            return StatusCode(StatusCodes.Status201Created, photo);
        });

    [HttpDelete("admin/places/{attractionId:guid}/photos/{mediaId:guid}")]
    [Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
    public Task<IActionResult> RemovePlacePhoto(Guid attractionId, Guid mediaId, CancellationToken ct) =>
        Run(async () =>
        {
            await media.RemovePlacePhotoAsync(attractionId, mediaId, ct);
            return NoContent();
        });

    // ---- Helpers ----------------------------------------------------------------

    private IActionResult Serve(MediaFile? file, string cacheControl)
    {
        if (file is null) return NotFound();

        Response.Headers.CacheControl = cacheControl;
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.MediaType);
    }

    private static IFormFile RequireFile(PhotoUploadForm form) =>
        form.File is { Length: > 0 } file
            ? file
            : throw new MediaException(MediaError.Invalid, "Choose a photo to upload.");

    private Guid UserId()
    {
        var subjects = User.FindAll(AuthConstants.JwtClaims.Subject).ToArray();
        return subjects.Length == 1 && Guid.TryParse(subjects[0].Value, out var id) && id != Guid.Empty
            ? id
            : throw new UnauthorizedAccessException();
    }

    private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized();
        }
        catch (MediaException ex)
        {
            var status = ex.Error switch
            {
                MediaError.NotFound => StatusCodes.Status404NotFound,
                MediaError.TooLarge => StatusCodes.Status413PayloadTooLarge,
                MediaError.UnsupportedType => StatusCodes.Status415UnsupportedMediaType,
                MediaError.Limit => StatusCodes.Status409Conflict,
                MediaError.StorageUnavailable => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status400BadRequest
            };
            return Problem(title: ex.Message, statusCode: status);
        }
    }
}

public sealed class PhotoUploadForm
{
    public IFormFile? File { get; init; }
}

/// <summary>Map pin of a provider's own listing.</summary>
[ApiController]
[Route("api/v1/provider/listings/{listingId:guid}/location")]
[Authorize(Roles = AuthConstants.Roles.ServiceProvider)]
public sealed class ProviderListingLocationController(IListingLocationService locations) : ControllerBase
{
    [HttpPut]
    public async Task<IActionResult> Set(Guid listingId, [FromBody] ListingLocationRequest request, CancellationToken ct)
    {
        var subjects = User.FindAll(AuthConstants.JwtClaims.Subject).ToArray();
        if (subjects.Length != 1 || !Guid.TryParse(subjects[0].Value, out var userId)) return Unauthorized();

        try
        {
            return await locations.SetAsync(userId, listingId, request.Latitude, request.Longitude, ct)
                ? Ok(new { latitude = request.Latitude, longitude = request.Longitude })
                : NotFound();
        }
        catch (ArgumentException ex)
        {
            return Problem(title: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}

public sealed class ListingLocationRequest
{
    public double? Latitude { get; init; }

    public double? Longitude { get; init; }
}

/// <summary>Review updates for the signed-in service provider (web portal notifications page).</summary>
[ApiController]
[Route("api/v1/provider/notifications")]
[Authorize(Roles = AuthConstants.Roles.ServiceProvider)]
public sealed class ProviderNotificationsController(
    Solo_Mate_backend.Services.ServiceProviders.ProviderNotificationService notifications) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int take = 50, CancellationToken ct = default)
    {
        var subjects = User.FindAll(AuthConstants.JwtClaims.Subject).ToArray();
        if (subjects.Length != 1 || !Guid.TryParse(subjects[0].Value, out var userId)) return Unauthorized();

        return Ok(await notifications.ListAsync(userId, take, ct));
    }
}
