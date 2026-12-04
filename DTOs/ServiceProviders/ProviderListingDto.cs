namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class ProviderListingDto
{
    public Guid ListingId { get; init; }

    public Guid ProviderId { get; init; }

    public Guid CategoryId { get; init; }

    public Guid? AttractionId { get; init; }

    public string ListingType { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? LocationLabel { get; init; }

    public double? Latitude { get; init; }

    public double? Longitude { get; init; }

    public decimal? PriceMin { get; init; }

    public decimal? PriceMax { get; init; }

    public string? CurrencyCode { get; init; }

    public string Status { get; init; } = string.Empty;

    public string Version { get; init; } = string.Empty;

    public string? ReviewFeedback { get; init; }

    public DateTime UpdatedAt { get; init; }
}
