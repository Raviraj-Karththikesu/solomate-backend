using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AdminListingQuery
{
    [RegularExpression("^(PendingReview|Published|ChangesRequested|Rejected|Unpublished|Draft)$")]
    public string? Status { get; init; }

    [StringLength(100)]
    public string? Search { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

public sealed record AdminListingDto(
    Guid ListingId,
    string Title,
    string BusinessName,
    string CategoryName,
    string Status,
    DateTimeOffset UpdatedAt,
    byte[] Version,
    // What the reviewer needs to judge the listing (all optional for older rows).
    string? ListingType = null,
    string? Description = null,
    string? LocationLabel = null,
    string? AttractionName = null,
    decimal? PriceMin = null,
    decimal? PriceMax = null,
    string? CurrencyCode = null,
    // The provider's map pin, otherwise the linked place's coordinates.
    double? Latitude = null,
    double? Longitude = null,
    // First image; served by GET api/v1/admin/listings/{id}/media/{mediaId}.
    Guid? ImageMediaId = null);

/// <summary>Approve (publishes), reject or send a pending listing back for changes.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdminListingReviewRequest
{
    [Required, RegularExpression("^(Approved|ChangesRequested|Rejected)$")]
    public required string Decision { get; init; }

    [Required, StringLength(1000)]
    public required string Reason { get; init; }

    [Required, MinLength(8), MaxLength(8)]
    public required byte[] ExpectedVersion { get; init; }
}
