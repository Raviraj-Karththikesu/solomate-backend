using Solo_Mate_backend.DTOs.Settings;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IUserPreferenceService
{
    // Missing persisted preferences must produce a not-found result.
    Task<UserPreferenceResponse> GetPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<UserPreferenceResponse> UpdatePreferencesAsync(
        Guid userId,
        UpdateUserPreferenceRequest request,
        CancellationToken cancellationToken = default);
}
