namespace Solo_Mate_backend.DTOs.ServiceProviders;

/// <summary>A published local experience a traveler can browse (Local Lens).</summary>
public sealed class LocalLensListingDto
{
    public Guid ListingId { get; init; }

    public string Title { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string ListingType { get; init; } = string.Empty;

    public string CategoryName { get; init; } = string.Empty;

    public string CategorySlug { get; init; } = string.Empty;

    public string BusinessName { get; init; } = string.Empty;

    public string? LocationLabel { get; init; }

    public double? Latitude { get; init; }

    public double? Longitude { get; init; }

    /// <summary>The catalogue place (Trip Planning attraction) this content belongs to, if any.</summary>
    public Guid? AttractionId { get; init; }

    /// <summary>First image of the listing; fetch it with GET listings/{listingId}/media/{imageMediaId}.</summary>
    public Guid? ImageMediaId { get; init; }

    /// <summary>Every image of the listing in display order; the first one is <see cref="ImageMediaId"/>.</summary>
    public IReadOnlyList<Guid> MediaIds { get; set; } = Array.Empty<Guid>();

    /// <summary>Distance in km from the searched point; set only for a nearby search.</summary>
    public double? DistanceKm { get; set; }

    public decimal? PriceMin { get; init; }

    public decimal? PriceMax { get; init; }

    public string? CurrencyCode { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed class LocalLensPageDto
{
    public IReadOnlyList<LocalLensListingDto> Items { get; init; } = Array.Empty<LocalLensListingDto>();

    public int Page { get; init; }

    public int PageSize { get; init; }

    public int Total { get; init; }
}

/// <summary>A nearby search: listings within <see cref="RadiusKm"/> of the point, nearest first.</summary>
public sealed record LocalLensNearPoint(double Latitude, double Longitude, double RadiusKm);
