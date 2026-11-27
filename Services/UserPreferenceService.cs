using Solo_Mate_backend.DTOs.Settings;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class UserPreferenceService
    : IUserPreferenceService
{
    private readonly IUserPreferenceRepository
        _preferenceRepository;

    public UserPreferenceService(
        IUserPreferenceRepository preferenceRepository)
    {
        ArgumentNullException.ThrowIfNull(
            preferenceRepository);

        _preferenceRepository =
            preferenceRepository;
    }

    // GET EXISTING PERSISTED PREFERENCES

    public async Task<bool> GetHelpingModeEnabledAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(userId);

        cancellationToken.ThrowIfCancellationRequested();

        var enabled = await _preferenceRepository
            .GetHelpingModeEnabledAsync(
                userId,
                cancellationToken);

        if (!enabled.HasValue)
        {
            throw new NotFoundException(
                "Traveler account not found.");
        }

        return enabled.Value;
    }

    public async Task<UserPreferenceResponse> GetPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            userId);

        var preferences =
            await _preferenceRepository
                .GetPreferencesAsync(
                    userId,
                    cancellationToken);

        if (preferences is null)
        {
            throw new NotFoundException(
                "Traveler preferences not found.");
        }

        // Do not fabricate default settings.
        // Do not create a record during a read.

        return preferences;
    }

    // EXPLICIT CREATE OR UPDATE

    public async Task<UserPreferenceResponse> UpdatePreferencesAsync(
        Guid userId,
        UpdateUserPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            userId);

        ArgumentNullException.ThrowIfNull(
            request);

        // Validate the canonical UTC concurrency token.
        if (request.ExpectedVersion is { } version &&
            version.Offset != TimeSpan.Zero)
        {
            throw new System.ComponentModel.DataAnnotations.ValidationException(
                "ExpectedVersion must use UTC (+00:00).");
        }

        // Validate language length, language format
        // and supported theme before persistence.

        ProfileServiceValidation.EnsureValid(
            ProfileInputValidator.Validate(request));

        var preferences =
            await _preferenceRepository
                .SavePreferencesAsync(
                    userId,
                    request,
                    cancellationToken);

        // Repository validates current Traveler
        // eligibility within the write transaction.

        if (preferences is null)
        {
            throw new NotFoundException(
                "Traveler account not found.");
        }

        return preferences;
    }
}
