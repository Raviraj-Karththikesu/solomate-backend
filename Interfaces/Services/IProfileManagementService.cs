using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IProfileManagementService : IProfileService
{
    Task<ProfileResponse> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ProfileResponse> CreateProfileAsync(
        Guid userId,
        CreateProfileRequest request,
        CancellationToken cancellationToken = default);

    Task<ProfileResponse> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default);
}
