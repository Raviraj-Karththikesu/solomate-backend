using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class UpdateProviderListingRequest
{
    public Guid? CategoryId { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    public string? LocationLabel { get; init; }

    public decimal? PriceMin { get; init; }

    public decimal? PriceMax { get; init; }

    public string? CurrencyCode { get; init; }

    [Required]
    public string? ExpectedVersion { get; init; }
}
