using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Services.ServiceProviders;

/// <summary>
/// Retrieves media metadata for listings owned
/// by an authenticated, active service provider.
/// </summary>
public interface IProviderMediaService
{
    Task<IReadOnlyList<ListingMediaDto>> GetOwnListingMediaAsync(
        Guid authenticatedUserId,
        Guid listingId,
        CancellationToken cancellationToken = default);
}
