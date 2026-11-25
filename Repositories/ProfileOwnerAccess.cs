using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories;

internal static class ProfileOwnerAccess
{
    internal static IQueryable<User> EligibleTravelers(
        AppDbContext dbContext,
        Guid userId)
    {
        return dbContext.Users
            .AsNoTracking()
            .Where(user =>
                user.UserId == userId &&
                user.IsActive &&
                user.Role == UserRole.Traveler);
    }

    internal static Task<ProfileIdentityResponse?> LockAsync(
        AppDbContext dbContext,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "An active database transaction is required.");
        }

        return dbContext.Users
            .FromSqlInterpolated(
                $"SELECT * FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [UserId] = {userId}")
            .AsNoTracking()
            .Where(user =>
                user.IsActive &&
                user.Role == UserRole.Traveler)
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
}
