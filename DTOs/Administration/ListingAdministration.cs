using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AdminListingQuery
{
    [RegularExpression("^(PendingReview|Published|ChangesRequested|Rejected|Unpublished|Draft|Archived)$")]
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

/// <summary>Publish, unpublish, delete (archive) or restore a listing outside the review queue.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdminListingStatusRequest
{
    [Required, RegularExpression("^(Published|Unpublished|Archived)$")]
    public required string TargetStatus { get; init; }

    [Required, StringLength(1000)]
    public required string Reason { get; init; }

    [Required, MinLength(8), MaxLength(8)]
    public required byte[] ExpectedVersion { get; init; }
}

/// <summary>An administrator's correction of a listing's text and prices; its status does not change.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdminListingUpdateRequest
{
    [Required, StringLength(150)]
    public required string Title { get; init; }

    [Required, StringLength(50)]
    public required string ListingType { get; init; }

    [StringLength(2000)]
    public string? Description { get; init; }

    [StringLength(200)]
    public string? LocationLabel { get; init; }

    public decimal? PriceMin { get; init; }

    public decimal? PriceMax { get; init; }

    [StringLength(3)]
    public string? CurrencyCode { get; init; }

    [Required, MinLength(8), MaxLength(8)]
    public required byte[] ExpectedVersion { get; init; }
}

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
