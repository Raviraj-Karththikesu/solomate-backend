using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Services.ServiceProviders;

public interface IProviderListingService
{
    Task<ProviderListingPageDto> GetOwnListingsAsync(
        Guid authenticatedUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ProviderListingDto?> GetOwnListingAsync(
        Guid authenticatedUserId,
        Guid listingId,
        CancellationToken cancellationToken = default);

    Task<ProviderListingDto> CreateDraftAsync(
        Guid authenticatedUserId,
        CreateProviderListingRequest request,
        CancellationToken cancellationToken = default);

    Task<ProviderListingDto> UpdateOwnListingAsync(
        Guid authenticatedUserId,
        Guid listingId,
        UpdateProviderListingRequest request,
        CancellationToken cancellationToken = default);

    Task<ProviderListingDto> SubmitOwnListingAsync(
        Guid authenticatedUserId,
        Guid listingId,
        SubmitListingRequest request,
        CancellationToken cancellationToken = default);
}
