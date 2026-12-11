using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Repositories.ServiceProviders;

/// <summary>
/// Returns dashboard statistics for an active service
/// provider's own business profile and listings.
/// </summary>
public sealed class ProviderDashboardRepository
    : IProviderDashboardRepository
{
    private readonly AppDbContext _context;

    public ProviderDashboardRepository(
        AppDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public async Task<ProviderDashboardSummaryDto?>
        GetOwnedSummaryAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
    {
        if (ownerUserId == Guid.Empty)
        {
            return null;
        }

        var strategy =
            _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<ProviderDashboardSummaryDto?>(
            async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Keep profile authorization and listing
            // statistics consistent within one read operation.
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var profileQuery =
                from profile in _context.ProviderProfiles
                    .AsNoTracking()

                join user in _context.Users.AsNoTracking()
                    on profile.OwnerUserId equals user.UserId

                where profile.OwnerUserId == ownerUserId
                    && user.IsActive
                    && user.Role == UserRole.ServiceProvider

                select new
                {
                    profile.ProviderId,
                    profile.BusinessName,
                    profile.Status
                };

            var profileResult =
                await profileQuery.SingleOrDefaultAsync(
                    cancellationToken);

            if (profileResult is null)
            {
                await transaction.CommitAsync(
                    cancellationToken);

                return null;
            }

            var listingCounts =
                await _context.ProviderListings
                    .AsNoTracking()
                    .Where(listing =>
                        listing.ProviderId ==
                        profileResult.ProviderId)
                    .GroupBy(listing => listing.Status)
                    .Select(group => new
                    {
                        Status = group.Key,
                        Count = group.Count()
                    })
                    .ToListAsync(cancellationToken);

            var counts = listingCounts.ToDictionary(
                item => item.Status,
                item => item.Count,
                StringComparer.Ordinal);

            // Fail safely if the persisted state is outside
            // the approved centralized lifecycle contract.
            foreach (var status in counts.Keys)
            {
                if (status is not (
                    "Draft" or
                    "PendingReview" or
                    "Published" or
                    "ChangesRequested" or
                    "Rejected" or
                    "Archived" or
                    "Unpublished"))
                {
                    throw new InvalidOperationException(
                        "Unsupported persisted listing status.");
                }
            }

            int CountFor(string status)
            {
                return counts.TryGetValue(
                    status, out var count)
                    ? count
                    : 0;
            }

            var result = new ProviderDashboardSummaryDto
            {
                ProviderId = profileResult.ProviderId,

                BusinessName = profileResult.BusinessName,

                ProfileStatus = profileResult.Status,

                TotalListings = counts.Values.Sum() - CountFor("Archived"), // deleted

                DraftListings = CountFor("Draft"),

                PendingReviewListings =
                    CountFor("PendingReview"),

                PublishedListings =
                    CountFor("Published"),

                ChangesRequestedListings =
                    CountFor("ChangesRequested"),

                RejectedListings =
                    CountFor("Rejected"),

                ArchivedListings =
                    CountFor("Archived"),

                UnpublishedListings =
                    CountFor("Unpublished")
            };

            await transaction.CommitAsync(
                cancellationToken);

            return result;
        });
    }
}
