using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Helpers;
using Microsoft.Extensions.DependencyInjection;
using System.Linq;
using Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[Authorize]
[Route("api/v1/attractions")]
public sealed class AttractionsController : ControllerBase
{
    private readonly IAttractionService _attractionService;
    private readonly ITripPlanningCaller _caller;

    public AttractionsController(
        IAttractionService attractionService,
        ITripPlanningCaller caller)
    {
        _attractionService = attractionService;
        _caller = caller;
    }

    // GET: api/v1/attractions

    [HttpGet]
    public async Task<ActionResult<PagedResultDto<AttractionDto>>>
        SearchAttractions(
            [FromQuery] AttractionSearchRequest request,
            CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized();
        }

        var userId =
            await _caller.ResolveTravelerUserIdAsync(
                User,
                cancellationToken);

        if (!userId.HasValue ||
            userId.Value == Guid.Empty)
        {
            return Forbid();
        }

        try
        {
            var result =
                await _attractionService.SearchAsync(
                    request,
                    cancellationToken);

            return Ok(result);
        }
        catch (ValidationException exception)
        {
            ModelState.AddModelError(
                string.Empty,
                exception.Message);

            return ValidationProblem(ModelState);
        }
    }

    // Separate live discovery from the curated, selectable catalogue.
    // The draftId is a stable internal reference identity. It is registered only during a validated trip write.
    [HttpGet("discover")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Discover(
        [FromQuery] Guid districtId, [FromQuery] Guid? interestId,
        [FromQuery] double startLat, [FromQuery] double startLng,
        [FromQuery] double radiusKm, [FromQuery] string? pageToken,
        [FromQuery] string? search,
        [FromServices] IPublicRouteLocationRepository locations,
        CancellationToken cancellationToken, [FromQuery] bool recommended = false)
    {
        if (User.Identity?.IsAuthenticated != true) return Unauthorized();
        var userId = await _caller.ResolveTravelerUserIdAsync(User, cancellationToken);
        if (!userId.HasValue || userId.Value == Guid.Empty) return Forbid();
        if (districtId == Guid.Empty || !DistanceCalculator.IsValidCoordinates(startLat, startLng) ||
            !double.IsFinite(radiusKm) || radiusKm < 1 || radiusKm > 50 || pageToken?.Length > 4096)
            return BadRequest("Choose a district, public starting point and radius between 1 and 50 km.");
        var district = (await _attractionService.GetDistrictsAsync(cancellationToken)).FirstOrDefault(x => x.Id == districtId);
        if (district is null) return BadRequest("Unknown district.");
        // Never accept arbitrary private GPS coordinates for Google requests.
        var publicPoint = await locations.FindPublicWaypointAsync(
            decimal.Round((decimal)startLat, 6, MidpointRounding.AwayFromZero),
            decimal.Round((decimal)startLng, 6, MidpointRounding.AwayFromZero), cancellationToken);
        if (publicPoint is null) return BadRequest("Select a public catalogue starting point.");
        var term = "tourist attractions";
        if (interestId.HasValue)
        {
            var interest = (await _attractionService.GetInterestsAsync(cancellationToken)).FirstOrDefault(x => x.Id == interestId.Value);
            if (interest is null) return BadRequest("Unknown interest.");
            term = DiscoveryTerm(interest.Name);
        }
        if (search?.Trim().Length > 80) return BadRequest("Search text must be at most 80 characters.");
        if (!string.IsNullOrWhiteSpace(search)) term = search.Trim();
        var provider = HttpContext.RequestServices.GetService<IPlaceDetailsProvider>();
        if (provider is null) return StatusCode(503, new { message = "Google Places is not enabled on the backend." });
        if (recommended && provider is not GooglePlacesService)
            return StatusCode(503, new { message = "Recommended places are unavailable." });
        var result = recommended && provider is GooglePlacesService google
            ? await google.SearchRecommendedAsync(term, publicPoint.Latitude, publicPoint.Longitude,
                radiusKm * 1000, pageToken, cancellationToken)
            : await provider.SearchPageAsync(term, publicPoint.Latitude, publicPoint.Longitude,
                radiusKm * 1000, pageToken, cancellationToken);
        if (result.Status != "Available")
            return StatusCode(503, new { message = string.Join(" ", result.Warnings) });
        // Apply the circular limit after the provider rectangle restriction.
        // The selected public starting point defines the search centre, not a district boundary.
        var places = result.Places.Where(p => !string.IsNullOrWhiteSpace(p.PlaceId) &&
                !string.IsNullOrWhiteSpace(p.DisplayName) && p.Latitude.HasValue && p.Longitude.HasValue)
            .Where(p => GoogleDraftReference.IsValidPlaceId(p.PlaceId))
            .Where(p => !recommended || (p.Rating is >= 4 and <= 5 && p.UserRatingCount is > 0 &&
                p.BusinessStatus is not ("CLOSED_PERMANENTLY" or "CLOSED_TEMPORARILY")))
            .Select(p => new { p.PlaceId, draftId = GoogleDraftReference.Create(districtId, p.PlaceId!),
                p.Rating, p.UserRatingCount,
                p.DisplayName, p.FormattedAddress, p.GoogleMapsUri, p.Attributions, p.Photo, p.Latitude, p.Longitude,
                distanceKm = DistanceCalculator.CalculateDistanceKm(publicPoint.Latitude, publicPoint.Longitude,
                    p.Latitude!.Value, p.Longitude!.Value) })
            .Where(p => p.distanceKm <= radiusKm)
            .GroupBy(p => p.PlaceId, StringComparer.Ordinal).Select(g => g.First())
            .OrderBy(p => p.distanceKm).ToArray();
        return Ok(new { places, result.NextPageToken, providerCount = result.Places.Count(), matchedCount = places.Length });
    }

    // Home's live nationwide recommendations; no device GPS or client key.
    [HttpGet("popular")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Popular(CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true) return Unauthorized();
        var userId = await _caller.ResolveTravelerUserIdAsync(User, cancellationToken);
        if (!userId.HasValue || userId.Value == Guid.Empty) return Forbid();
        if (HttpContext.RequestServices.GetService<IPlaceDetailsProvider>() is not GooglePlacesService provider)
            return StatusCode(503, new { message = "Google Places is not enabled." });
        var places = await provider.SearchPopularAsync(cancellationToken);
        if (places is null) return StatusCode(503, new { message = "Popular destinations are unavailable." });
        return Ok(new { places });
    }

    [HttpGet("discover/details")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DiscoveryVisitorDetails([FromQuery] string placeId, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true) return Unauthorized();
        var userId = await _caller.ResolveTravelerUserIdAsync(User, cancellationToken);
        if (!userId.HasValue || userId.Value == Guid.Empty) return Forbid();
        if (HttpContext.RequestServices.GetService<IPlaceDetailsProvider>() is not GooglePlacesService provider)
            return StatusCode(503, new { message = "Google Places is not enabled." });
        try
        {
            var details = await provider.GetVisitorDetailsAsync(placeId, cancellationToken);
            return details.HasValue ? Ok(details.Value) : StatusCode(503, new { message = "Place details are unavailable." });
        }
        catch (ValidationException) { return BadRequest("Invalid place identifier."); }
    }

    [HttpGet("discover/photo")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> DiscoveryPhoto([FromQuery] string name, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true) return Unauthorized();
        var userId = await _caller.ResolveTravelerUserIdAsync(User, cancellationToken);
        if (!userId.HasValue || userId.Value == Guid.Empty) return Forbid();
        var provider = HttpContext.RequestServices.GetService<IPlaceDetailsProvider>();
        if (provider is null) return StatusCode(503, new { message = "Google Places is not enabled." });
        try
        {
            var uri = await provider.GetPhotoUriAsync(name, cancellationToken);
            if (uri is null) return NotFound(new { message = "Photo unavailable." });
            return Ok(new { photoUri = uri });
        }
        catch (ValidationException) { return BadRequest("Invalid photo reference."); }
    }

    // Photos for curated catalogue entries, resolved only from public attraction coordinates.
    // Do not replace the catalogue identity or persist provider photo references/URLs.
    [HttpGet("{attractionId:guid}/photo")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CataloguePhoto(Guid attractionId, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true) return Unauthorized();
        var userId = await _caller.ResolveTravelerUserIdAsync(User, cancellationToken);
        if (!userId.HasValue || userId.Value == Guid.Empty) return Forbid();
        var place = await _attractionService.GetByIdAsync(attractionId, cancellationToken);
        if (place is null || place.Latitude is not double lat || place.Longitude is not double lng ||
            !DistanceCalculator.IsValidCoordinates(lat, lng))
            return NotFound(new { photoCode = "CATALOGUE_COORDINATES" });
        var provider = HttpContext.RequestServices.GetService<IPlaceDetailsProvider>();
        if (provider is null) return StatusCode(503, new { photoCode = "PLACES_DISABLED" });
        if (string.IsNullOrWhiteSpace(place.Name) || place.Name.Length > 180)
            return NotFound(new { photoCode = "CATALOGUE_NAME" });
        var expected = CataloguePhotoName(place.Name);
        if (expected.Length == 0) return NotFound(new { photoCode = "CATALOGUE_NAME" });

        // A curated place ID, when present, is safer than guessing by a name.
        PlaceDetailsResult? match = null;
        if (GoogleDraftReference.IsValidPlaceId(place.GooglePlaceId))
        {
            var details = await provider.GetPlaceAsync(place.GooglePlaceId!, cancellationToken);
            if (details.Status != "Available") return StatusCode(503, new { photoCode = "DETAILS_FAILED" });
            if (details.PlaceId != place.GooglePlaceId || !CataloguePhotoNear(details, lat, lng))
                return NotFound(new { photoCode = "ID_LOCATION_MISMATCH" });
            match = details;
        }
        else
        {
            // First use the existing restricted search (which includes photos).
            var result = await provider.SearchPageAsync(place.Name + ", Sri Lanka", lat, lng,
                1500, null, cancellationToken);
            if (result.Status != "Available") return StatusCode(503, new { photoCode = "SEARCH_FAILED" });
            var matches = CataloguePhotoMatches(result.Places, expected, lat, lng);
            if (matches.Length > 1) return NotFound(new { photoCode = "AMBIGUOUS_MATCH" });
            if (matches.Length == 1) match = matches[0];
            else
            {
                // One bounded retry with a location-biased query and known aliases.
                // Still require an exact canonical name, unique ID and nearby coordinates.
                var query = expected switch
                {
                    "jaffnafort" => "Jaffna Fort",
                    "nallurkandasamytemple" => "Nallur Kandaswamy Kovil",
                    _ => place.Name
                };
                var fallback = await provider.SearchTextAsync(query, lat, lng, 1500, cancellationToken);
                if (fallback.Status != "Available") return StatusCode(503, new { photoCode = "FALLBACK_SEARCH_FAILED" });
                matches = CataloguePhotoMatches(fallback.Places, expected, lat, lng);
                if (matches.Length != 1) return NotFound(new { photoCode = matches.Length == 0 ? "NO_MATCH" : "AMBIGUOUS_MATCH" });
                match = matches[0];
            }
            // The ordinary text search field mask omits photos. Resolve fresh details
            // using the matched ID, not a photo from a different search result.
            if (match.Photo is null)
            {
                var details = await provider.GetPlaceAsync(match.PlaceId!, cancellationToken);
                if (details.Status != "Available") return StatusCode(503, new { photoCode = "DETAILS_FAILED" });
                if (details.PlaceId != match.PlaceId || !CataloguePhotoNear(details, lat, lng))
                    return NotFound(new { photoCode = "ID_LOCATION_MISMATCH" });
                match = details;
            }
        }
        if (match.Photo is null) return NotFound(new { photoCode = "NO_PROVIDER_PHOTO" });
        var uri = await provider.GetPhotoUriAsync(match.Photo.Name, cancellationToken);
        if (uri is null) return StatusCode(503, new { photoCode = "PHOTO_MEDIA_FAILED" });
        return Ok(new { photoUri = uri, authors = match.Photo.Authors, attributions = match.Attributions });
    }

    private static bool CataloguePhotoNear(PlaceDetailsResult p, double lat, double lng) =>
        p.Latitude is double pLat && p.Longitude is double pLng &&
        DistanceCalculator.IsValidCoordinates(pLat, pLng) &&
        DistanceCalculator.CalculateDistanceKm(lat, lng, pLat, pLng) <= 1.0;

    private static PlaceDetailsResult[] CataloguePhotoMatches(IEnumerable<PlaceDetailsResult> places,
        string expected, double lat, double lng) =>
        places.Where(p => GoogleDraftReference.IsValidPlaceId(p.PlaceId) && p.DisplayName != null &&
                CataloguePhotoName(p.DisplayName) == expected && CataloguePhotoNear(p, lat, lng))
            .GroupBy(p => p.PlaceId, StringComparer.Ordinal).Select(g => g.First()).ToArray();

    private static string CataloguePhotoName(string name)
    {
        var normalized = new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray())
            .Replace("kandaswamy", "kandasamy")
            .Replace("kandaswami", "kandasamy")
            .Replace("kandhaswamy", "kandasamy")
            .Replace("kandhasamy", "kandasamy");
        return normalized switch
        {
            "jaffnadutchfort" or "dutchfortjaffna" or "fortjaffna" => "jaffnafort",
            "nallurkandasamykovil" or "nallurkandasamykoyil" or "nallurkandasamykoil" or
                "nallurkandasamy" or "nallurtemple" or "nallurkovil" => "nallurkandasamytemple",
            _ => normalized
        };
    }

    private static string DiscoveryTerm(string name)
    {
        var n = name.ToLowerInvariant();
        if (n.Contains("hiking")) return "hiking trails";
        if (n.Contains("nature")) return "nature attractions";
        if (n.Contains("waterfall")) return "waterfalls";
        if (n.Contains("culture")) return "cultural attractions";
        if (n.Contains("histor")) return "historic landmarks";
        if (n.Contains("food")) return "local restaurants";
        if (n.Contains("beach")) return "beaches";
        if (n.Contains("wildlife")) return "wildlife attractions";
        if (n.Contains("camp")) return "campgrounds";
        if (n.Contains("photo")) return "scenic viewpoints";
        if (n.Contains("adventure")) return "outdoor adventure attractions";
        return name + " attractions";
    }

    // GET: api/v1/attractions/{attractionId}

    [HttpGet("{attractionId:guid}")]
    public async Task<ActionResult<AttractionDto>>
        GetAttraction(
            Guid attractionId,
            CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized();
        }

        var userId =
            await _caller.ResolveTravelerUserIdAsync(
                User,
                cancellationToken);

        if (!userId.HasValue ||
            userId.Value == Guid.Empty)
        {
            return Forbid();
        }

        if (attractionId == Guid.Empty)
        {
            return BadRequest(
                "AttractionId must not be empty.");
        }

        var result =
            await _attractionService.GetByIdAsync(
                attractionId,
                cancellationToken);

        if (result is null)
        {
            return NotFound();
        }

        return Ok(result);
    }

    // GET: api/v1/districts and api/v1/interests (read-only catalogues for pickers)

    [HttpGet("~/api/v1/districts")]
    public Task<ActionResult<IReadOnlyList<CatalogueItemDto>>> GetDistricts(
        CancellationToken cancellationToken) =>
        GetCatalogueAsync(_attractionService.GetDistrictsAsync, cancellationToken);

    [HttpGet("~/api/v1/interests")]
    public Task<ActionResult<IReadOnlyList<CatalogueItemDto>>> GetInterests(
        CancellationToken cancellationToken) =>
        GetCatalogueAsync(_attractionService.GetInterestsAsync, cancellationToken);

    private async Task<ActionResult<IReadOnlyList<CatalogueItemDto>>> GetCatalogueAsync(
        Func<CancellationToken, Task<IReadOnlyList<CatalogueItemDto>>> load,
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized();
        }

        var userId = await _caller.ResolveTravelerUserIdAsync(User, cancellationToken);

        if (!userId.HasValue || userId.Value == Guid.Empty)
        {
            return Forbid();
        }

        return Ok(await load(cancellationToken));
    }
}
