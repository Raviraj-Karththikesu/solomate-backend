namespace Solo_Mate_backend.Models;

public class ProviderListing
{
    public Guid ListingId { get; set; } = Guid.NewGuid();

    public Guid ProviderId { get; set; }

    public Guid CategoryId { get; set; }

    /// <summary>
    /// The catalogue place this Local Lens content belongs to (optional: a
    /// listing may describe a service that is not tied to one place). The
    /// same Attractions row is used by Trip Planning, so both modules refer
    /// to the same place.
    /// </summary>
    public Guid? AttractionId { get; set; }

    public string ListingType { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? LocationLabel { get; set; }

    /// <summary>Optional map point the provider picked for this listing.</summary>
    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    public decimal? PriceMin { get; set; }

    public decimal? PriceMax { get; set; }

    public string? CurrencyCode { get; set; }

    public string Status { get; set; } = "Draft";

    public DateTimeOffset UpdatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
