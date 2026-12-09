using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories;

public sealed class ProfileRepository
    : IProfileManagementRepository
{
    private readonly AppDbContext _dbContext;

    public ProfileRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<ProfileIdentityResponse?> GetIdentityAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return ProfileOwnerAccess
            .EligibleTravelers(_dbContext, userId)
            .Select(user => new ProfileIdentityResponse
            {
                UserId = user.UserId,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                IsEmailVerified = user.IsEmailVerified,
                CreatedAt = user.CreatedAt
            })
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ProfileResponse?> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var result = await (
            from user in ProfileOwnerAccess
                .EligibleTravelers(_dbContext, userId)
            join profile in _dbContext.Profiles.AsNoTracking()
                on user.UserId equals profile.UserId
            select new
            {
                Identity = new ProfileIdentityResponse
                {
                    UserId = user.UserId,
                    FullName = user.FullName,
                    Email = user.Email,
                    PhoneNumber = user.PhoneNumber,
                    IsEmailVerified = user.IsEmailVerified,
                    CreatedAt = user.CreatedAt
                },
                Profile = profile
            })
            .SingleOrDefaultAsync(cancellationToken);

        return result is null
            ? null
            : Map(result.Identity, result.Profile);
    }

    public async Task<ProfileWriteResult> CreateProfileAsync(
        Guid userId,
        string displayName,
        string countryCode,
        string? city,
        string? bio,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            userId,
            cancellationToken);

        if (identity is null)
        {
            return new ProfileWriteResult(
                ProfileWriteStatus.NotFound,
                null);
        }

        var exists = await _dbContext.Profiles
            .AnyAsync(
                profile => profile.UserId == userId,
                cancellationToken);

        if (exists)
        {
            return new ProfileWriteResult(
                ProfileWriteStatus.Conflict,
                null);
        }

        var now = DateTimeOffset.UtcNow;

        var profile = new Profile
        {
            UserId = userId,
            DisplayName = displayName,
            CountryCode = countryCode,
            City = city,
            Bio = bio,
            PhotoMediaKey = null,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _dbContext.Profiles.Add(profile);

        try
        {
            try
            {
                await _dbContext.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateException exception)
                when (exception.InnerException is SqlException sql &&
                      sql.Number is 2601 or 2627)
            {
                await transaction.RollbackAsync(
                    CancellationToken.None);

                return new ProfileWriteResult(
                    ProfileWriteStatus.Conflict,
                    null);
            }

            var response = Map(identity, profile);

            await transaction.CommitAsync(cancellationToken);

            return new ProfileWriteResult(
                ProfileWriteStatus.Created,
                response);
        }
        finally
        {
            _dbContext.Entry(profile).State =
                EntityState.Detached;
        }
    }

    public async Task<ProfileWriteResult> UpdateProfileAsync(
        Guid userId,
        string displayName,
        string countryCode,
        string? city,
        string? bio,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(
            expectedRowVersion);

        if (expectedRowVersion.Length != 8)
        {
            throw new ArgumentException(
                "Expected RowVersion must contain eight bytes.",
                nameof(expectedRowVersion));
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            userId,
            cancellationToken);

        if (identity is null)
        {
            return new ProfileWriteResult(
                ProfileWriteStatus.NotFound,
                null);
        }

        // Read fresh persisted state rather than reusing
        // a previously tracked Profile instance.
        var profile = await _dbContext.Profiles
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.UserId == userId,
                cancellationToken);

        if (profile is null)
        {
            return new ProfileWriteResult(
                ProfileWriteStatus.NotFound,
                null);
        }

        if (!profile.RowVersion.SequenceEqual(
                expectedRowVersion))
        {
            return new ProfileWriteResult(
                ProfileWriteStatus.Conflict,
                null);
        }

        var entry = _dbContext.Profiles.Attach(profile);

        try
        {
            entry.Property(item => item.RowVersion)
                .OriginalValue = expectedRowVersion.ToArray();

            profile.DisplayName = displayName;
            profile.CountryCode = countryCode;
            profile.City = city;
            profile.Bio = bio;

            var now = DateTimeOffset.UtcNow;

            profile.UpdatedAtUtc =
                now >= profile.UpdatedAtUtc
                    ? now
                    : profile.UpdatedAtUtc;

            // Enforce optimistic concurrency even when
            // all submitted values are unchanged.
            entry.Property(item => item.UpdatedAtUtc)
                .IsModified = true;

            try
            {
                await _dbContext.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync(
                    CancellationToken.None);

                return new ProfileWriteResult(
                    ProfileWriteStatus.Conflict,
                    null);
            }

            var response = Map(identity, profile);

            await transaction.CommitAsync(cancellationToken);

            return new ProfileWriteResult(
                ProfileWriteStatus.Updated,
                response);
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    private static ProfileResponse Map(
        ProfileIdentityResponse identity,
        Profile profile)
    {
        return new ProfileResponse
        {
            UserId = identity.UserId,
            FullName = identity.FullName,
            Email = identity.Email,
            PhoneNumber = identity.PhoneNumber,
            IsEmailVerified = identity.IsEmailVerified,
            CreatedAt = identity.CreatedAt,

            DisplayName = profile.DisplayName,
            CountryCode = profile.CountryCode,
            City = profile.City,
            Bio = profile.Bio,

            PhotoUrl = profile.PhotoMediaKey is { } photoKey
                ? Solo_Mate_backend.Services.Media.MediaService.ProfilePhotoUrl(identity.UserId, photoKey)
                : null,

            CreatedAtUtc = profile.CreatedAtUtc,
            UpdatedAtUtc = profile.UpdatedAtUtc,

            RowVersion = Convert.ToBase64String(
                profile.RowVersion)
        };
    }
}
