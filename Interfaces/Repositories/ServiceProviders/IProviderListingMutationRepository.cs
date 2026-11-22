using Solo_Mate_backend.DTOs.ServiceProviders;
namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
/// <summary>
/// Defines atomic, owner-scoped provider listing mutations.
///
/// Implementations must enforce account authorization,
/// provider ownership, approved lifecycle rules,
/// category eligibility and effective field validation.
///
/// Existing-resource mutations require an eight-byte
/// ExpectedVersion check within the transaction.
///
/// Successful operations return committed persisted values.
/// No-op updates must not perform unnecessary writes.
/// </summary>
public interface IProviderListingMutationRepository
{
    Task<ProviderListingDto> CreateOwnedDraftAsync(
        Guid authenticatedUserId,
        CreateProviderListingRequest request,
        CancellationToken cancellationToken = default);
    Task<ProviderListingDto> UpdateOwnedAsync(
        Guid authenticatedUserId,
        Guid listingId,
        UpdateProviderListingRequest request,
        CancellationToken cancellationToken = default);
    Task<ProviderListingDto> SubmitOwnedAsync(
        Guid authenticatedUserId,
        Guid listingId,
        SubmitListingRequest request,
        CancellationToken cancellationToken = default);
}
