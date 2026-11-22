using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

/// <summary>
/// Returns media metadata for an authorized owned listing.
/// Null indicates an unavailable or non-owned resource.
/// An empty collection indicates an owned listing without media.
/// </summary>
public interface IProviderMediaRepository
{
    Task<IReadOnlyList<ListingMediaDto>?> GetOwnedListingMediaAsync(
        Guid ownerUserId,
        Guid listingId,
        CancellationToken cancellationToken = default);
}
