using System.Data;
using System.ComponentModel.DataAnnotations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Settings;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services;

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

        if (request.ExpectedVersion is { } version &&
            version.Offset != TimeSpan.Zero)
        {
            throw new ValidationException(
                "ExpectedVersion must use UTC (+00:00).");
        }

        if (existing is null && request.ExpectedVersion.HasValue)
        {
            throw new ProfileConflictException(
                "Preference version conflict. Reload before retrying.");
        }

        if (existing is not null &&
            (!request.ExpectedVersion.HasValue ||
             request.ExpectedVersion.Value != existing.UpdatedAtUtc))
        {
            throw new ProfileConflictException(
                "Preferences changed. Reload before retrying.");
        }

        var now = DateTimeOffset.UtcNow;

        if (existing is not null &&
            now <= existing.UpdatedAtUtc)
        {
            now = existing.UpdatedAtUtc.AddTicks(1);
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

                HelpingModeEnabled = false,

                UpdatedAtUtc = now
            };

            _dbContext.UserPreferences.Add(preference);

            try
            {
                await _dbContext.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException sql &&
                      (sql.Number is 2601 or 2627))
            {
                throw new ProfileConflictException(
                    "Preferences created concurrently. Reload before retrying.");
            }
            finally
            {
                _dbContext.Entry(preference).State =
                    EntityState.Detached;
            }
        }
        else
        {
            // Use existing UpdatedAtUtc as the concurrency token.
            // Preserve HelpingModeEnabled and unrelated columns.
            var expectedVersion = request.ExpectedVersion
                ?? throw new ProfileConflictException(
                    "Expected preference version is required.");

            var affectedRows =
                await _dbContext.UserPreferences
                    .Where(item =>
                        item.UserId == userId &&
                        item.UpdatedAtUtc == expectedVersion)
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
                throw new ProfileConflictException(
                    "Preferences changed during update. Reload before retrying.");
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
