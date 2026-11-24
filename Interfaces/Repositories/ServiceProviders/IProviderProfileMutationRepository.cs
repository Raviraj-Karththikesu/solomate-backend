using Solo_Mate_backend.DTOs.ServiceProviders;
namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
/// <summary>
/// Defines atomic, owner-scoped provider profile mutations.
///
/// Implementations must revalidate active account access,
/// ownership, lifecycle, eligibility and persisted rowversion
/// inside the approved transaction boundary.
///
/// Successful operations return committed persisted values.
/// Valid no-op updates must preserve the existing rowversion.
/// Unapproved policy-dependent operations must fail closed.
/// </summary>
public interface IProviderProfileMutationRepository
{
    Task<ProviderProfileDto> CreateOwnedAsync(
        Guid authenticatedUserId,
        CreateProviderProfileRequest request,
        CancellationToken cancellationToken = default);

    Task<ProviderProfileDto> UpdateOwnedAsync(
        Guid authenticatedUserId,
        UpdateProviderProfileRequest request,
        CancellationToken cancellationToken = default);
    Task<ProviderProfileDto> SubmitOwnedAsync(
        Guid authenticatedUserId,
        SubmitProviderProfileRequest request,
        CancellationToken cancellationToken = default);
}
