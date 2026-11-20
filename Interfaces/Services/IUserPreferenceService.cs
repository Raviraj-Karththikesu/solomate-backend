using Solo_Mate_backend.DTOs.Settings;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IUserPreferenceService
{
    Task<UserPreferenceResponse> GetPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<UserPreferenceResponse> UpdatePreferencesAsync(
        Guid userId,
        UpdateUserPreferenceRequest request,
        CancellationToken cancellationToken = default);
}
