using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Services.ServiceProviders;

public interface IProviderProfileService
{
    Task<ProviderProfileDto?> GetOwnProfileAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken = default);

    Task<ProviderProfileDto> CreateOwnProfileAsync(
        Guid authenticatedUserId,
        CreateProviderProfileRequest request,
        CancellationToken cancellationToken = default);

    Task<ProviderProfileDto> UpdateOwnProfileAsync(
        Guid authenticatedUserId,
        UpdateProviderProfileRequest request,
        CancellationToken cancellationToken = default);

    Task<ProviderProfileDto> SubmitOwnProfileAsync(
        Guid authenticatedUserId,
        SubmitProviderProfileRequest request,
        CancellationToken cancellationToken = default);
}
