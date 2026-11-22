using Solo_Mate_backend.DTOs.Settings;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IUserPreferenceRepository
{
    // Return null when no persisted preferences exist.
    // Null means the account is missing or ineligible.
    // Missing preference records mean Helping Mode OFF.
    Task<bool?> GetHelpingModeEnabledAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<UserPreferenceResponse?> GetPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    // Return null when the account is not an eligible Traveler.
    Task<UserPreferenceResponse?> SavePreferencesAsync(
        Guid userId,
        UpdateUserPreferenceRequest request,
        CancellationToken cancellationToken = default);
}
