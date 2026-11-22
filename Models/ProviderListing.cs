namespace Solo_Mate_backend.Models;

public class ProviderListing
{
    public Guid ListingId { get; set; } = Guid.NewGuid();

    public Guid ProviderId { get; set; }

    public Guid CategoryId { get; set; }

    public string ListingType { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? LocationLabel { get; set; }

    public decimal? PriceMin { get; set; }

    public decimal? PriceMax { get; set; }

    public string? CurrencyCode { get; set; }

    public string Status { get; set; } = "Draft";

    public DateTimeOffset UpdatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
