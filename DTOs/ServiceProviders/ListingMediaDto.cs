namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class ListingMediaDto
{
    public Guid MediaId { get; init; }

    public Guid ListingId { get; init; }

    public string MediaType { get; init; }
        = string.Empty;

    public int SortOrder { get; init; }
}
