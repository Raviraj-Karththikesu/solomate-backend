using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Settings;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories;

public sealed class UserPreferenceRepository
    : IUserPreferenceRepository
{
    private readonly AppDbContext _dbContext;

    public UserPreferenceRepository(
        AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool?> GetHelpingModeEnabledAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return ProfileOwnerAccess
            .EligibleTravelers(_dbContext, userId)
            .Select(user => (bool?)(
                _dbContext.UserPreferences
                    .AsNoTracking()
                    .Where(preference =>
                        preference.UserId == user.UserId)
                    .Select(preference =>
                        (bool?)preference.HelpingModeEnabled)
                    .FirstOrDefault() ?? false))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<UserPreferenceResponse?> GetPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return (
            from user in ProfileOwnerAccess
                .EligibleTravelers(_dbContext, userId)

            join preference in _dbContext.UserPreferences
                .AsNoTracking()

                on user.UserId equals preference.UserId

            select new UserPreferenceResponse
            {
                PreferredLanguageCode =
                    preference.LanguageCode,

                Theme = preference.ThemeMode,

                UpdatedAtUtc = preference.UpdatedAtUtc
            })
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<UserPreferenceResponse?> SavePreferencesAsync(
        Guid userId,
        UpdateUserPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        // Serialize writes for this owner and verify
        // current account eligibility inside the transaction.

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            userId,
            cancellationToken);

        if (identity is null)
        {
            return null;
        }

        var existing = await _dbContext.UserPreferences
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.UserId == userId,
                cancellationToken);

        var now = DateTimeOffset.UtcNow;

        if (existing is not null &&
            existing.UpdatedAtUtc > now)
        {
            now = existing.UpdatedAtUtc;
        }

        if (existing is null)
        {
            // Explicit save creates the first record.
            // GET operations never create default records.

            var preference = new UserPreference
            {
                UserId = userId,

                LanguageCode =
                    request.PreferredLanguageCode,

                ThemeMode = request.Theme,

                UpdatedAtUtc = now
            };

            _dbContext.UserPreferences.Add(preference);

            try
            {
                await _dbContext.SaveChangesAsync(
                    cancellationToken);
            }
            finally
            {
                _dbContext.Entry(preference).State =
                    EntityState.Detached;
            }
        }
        else
        {
            // Owner-scoped update without introducing
            // a concurrency token absent from the schema.

            var affectedRows =
                await _dbContext.UserPreferences
                    .Where(item => item.UserId == userId)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(
                                item => item.LanguageCode,
                                request.PreferredLanguageCode)
                            .SetProperty(
                                item => item.ThemeMode,
                                request.Theme)
                            .SetProperty(
                                item => item.UpdatedAtUtc,
                                now),
                        cancellationToken);

            if (affectedRows != 1)
            {
                throw new DbUpdateConcurrencyException(
                    "The preference record changed unexpectedly.");
            }
        }

        var response = new UserPreferenceResponse
        {
            PreferredLanguageCode =
                request.PreferredLanguageCode,

            Theme = request.Theme,

            UpdatedAtUtc = now
        };

        await transaction.CommitAsync(
            cancellationToken);

        return response;
    }
}
