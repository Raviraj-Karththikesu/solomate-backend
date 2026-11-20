using Solo_Mate_backend.DTOs.Settings;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IUserPreferenceRepository
{
    Task<UserPreferenceResponse?> GetPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<UserPreferenceResponse> SavePreferencesAsync(
        Guid userId,
        UpdateUserPreferenceRequest request,
        CancellationToken cancellationToken = default);
}
