namespace Solo_Mate_backend.DTOs.ServiceProviders;

/// <summary>Returned after a media change; the listing version advances with every media mutation.</summary>
public sealed class ProviderMediaMutationResponse
{
    public required ListingMediaDto Media { get; init; }
    public required string ListingVersion { get; init; }
}

public sealed class ProviderListingVersionResponse
{
    public required Guid ListingId { get; init; }
    public required string ListingVersion { get; init; }
}

/// <summary>Returned after an evidence upload; the storage key is never exposed.</summary>
public sealed class ProviderDocumentMutationResponse
{
    public required ProviderDocumentDto Document { get; init; }
    public required string ProfileVersion { get; init; }
}
