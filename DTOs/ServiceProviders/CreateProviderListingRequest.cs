using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class CreateProviderListingRequest
{
    [Required]
    public Guid? CategoryId { get; init; }

    [Required]
    public string ListingType { get; init; } = string.Empty;

    [Required]
    public string Title { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? LocationLabel { get; init; }

    public decimal? PriceMin { get; init; }

    public decimal? PriceMax { get; init; }

    public string? CurrencyCode { get; init; }

    /// <summary>Optional catalogue place this Local Lens content belongs to.</summary>
    public Guid? AttractionId { get; init; }
}
