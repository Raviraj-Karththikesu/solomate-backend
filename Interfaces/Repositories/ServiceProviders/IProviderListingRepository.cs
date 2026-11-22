using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

/// <summary>
/// Owner-scoped listing read contract.
/// Pagination inputs must be validated by the service.
/// </summary>
public interface IProviderListingRepository
{
    Task<ProviderListingPageDto> GetOwnedListingsAsync(
        Guid ownerUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ProviderListingDto?> GetOwnedListingAsync(
        Guid ownerUserId,
        Guid listingId,
        CancellationToken cancellationToken = default);
}
