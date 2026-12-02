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

        return Ok(await _repository.SearchPublishedAsync(
            category, search, page, pageSize, cancellationToken));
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
