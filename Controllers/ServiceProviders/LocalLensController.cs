using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Controllers.ServiceProviders;

// Enabled only with the ServiceProviders development module (see DevelopmentProviderControllers).
[NonController]
[ApiController]
[Authorize(Roles = "TRAVELER")]
[Route("api/v1/local-lens")]
public sealed class LocalLensController : ControllerBase
{
    private const int MaxPageSize = 50;
    private const double DefaultRadiusKm = 10;
    private const double MaxRadiusKm = 50;

    private readonly ILocalLensRepository _repository;
    private readonly IServiceCategoryRepository _categories;

    public LocalLensController(
        ILocalLensRepository repository,
        IServiceCategoryRepository categories)
    {
        _repository = repository;
        _categories = categories;
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<ServiceCategoryDto>>> Categories(
        CancellationToken cancellationToken) =>
        Ok(await _categories.GetActiveCategoriesAsync(cancellationToken));

    [HttpGet("listings")]
    public async Task<ActionResult<LocalLensPageDto>> Listings(
        [FromQuery] string? category,
        [FromQuery] string? search,
        [FromQuery] Guid? attractionId,
        [FromQuery] double? latitude,
        [FromQuery] double? longitude,
        [FromQuery] double? radiusKm,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > MaxPageSize
            || (category is { Length: > 100 }) || (search is { Length: > 100 }))
        {
            return ValidationProblem(
                "page must be >= 1, pageSize 1-50, category and search at most 100 characters.");
        }

        LocalLensNearPoint? near = null;
        if (latitude.HasValue || longitude.HasValue || radiusKm.HasValue)
        {
            var radius = radiusKm ?? DefaultRadiusKm;
            if (latitude is not { } lat || longitude is not { } lng
                || !double.IsFinite(lat) || lat is < -90 or > 90
                || !double.IsFinite(lng) || lng is < -180 or > 180
                || !double.IsFinite(radius) || radius < 1 || radius > MaxRadiusKm)
            {
                return ValidationProblem(
                    "Send latitude (-90 to 90) and longitude (-180 to 180) together; radiusKm must be 1-50.");
            }

            near = new LocalLensNearPoint(lat, lng, radius);
        }

        return Ok(await _repository.SearchPublishedAsync(
            category, search, page, pageSize, cancellationToken, attractionId, near));
    }

    /// <summary>
    /// An image of a published listing. Only visible listings' images are served, only
    /// through this authenticated route; the storage key never leaves the server.
    /// </summary>
    [HttpGet("listings/{listingId:guid}/media/{mediaId:guid}")]
    public async Task<IActionResult> Media(
        Guid listingId,
        Guid mediaId,
        [FromServices] IServiceProvider services,
        CancellationToken cancellationToken)
    {
        // Visibility first: a hidden listing's image is 404 whatever the storage state.
        var media = await _repository.GetPublishedMediaAsync(
            listingId, mediaId, cancellationToken);
        if (media is null)
        {
            return NotFound();
        }

        var reader = services.GetService<
            Solo_Mate_backend.Services.ServiceProviders.IProviderFileReader>();
        if (reader is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var stream = await reader.OpenReadAsync(media.Value.StorageKey, cancellationToken);
        if (stream is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "private, max-age=300";
        Response.Headers["X-Content-Type-Options"] = "nosniff";

        return File(stream, media.Value.MediaType);
    }

    [HttpGet("listings/{listingId:guid}")]
    public async Task<ActionResult<LocalLensListingDto>> Listing(
        Guid listingId,
        CancellationToken cancellationToken)
    {
        var listing = await _repository.GetPublishedAsync(listingId, cancellationToken);
        return listing is null ? NotFound() : Ok(listing);
    }
}
