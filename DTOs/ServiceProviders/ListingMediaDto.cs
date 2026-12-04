namespace Solo_Mate_backend.DTOs.ServiceProviders;

/// <summary>A catalogue place a provider may attach Local Lens content to.</summary>
public sealed class ProviderPlaceDto
{
    public Guid AttractionId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string DistrictName { get; init; } = string.Empty;

    /// <summary>Where the place is, so the map can start there before a pin is dropped.</summary>
    public double Latitude { get; init; }

    public double Longitude { get; init; }
}

public sealed class ListingMediaDto
{
    public Guid MediaId { get; init; }

    public Guid ListingId { get; init; }

    public string MediaType { get; init; }
        = string.Empty;

    public int SortOrder { get; init; }
}
