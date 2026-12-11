using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories.ServiceProviders;

/// <summary>
/// Provides owner-scoped listing reads with deterministic
/// pagination and safe response projections.
/// </summary>
public sealed class ProviderListingRepository
    : IProviderListingRepository
{
    private readonly AppDbContext _context;

    public ProviderListingRepository(AppDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    private IQueryable<ProviderListing> OwnedListings(
        Guid ownerUserId)
    {
        return
            from listing in _context.ProviderListings.AsNoTracking()

            join profile in _context.ProviderProfiles.AsNoTracking()
                on listing.ProviderId equals profile.ProviderId

            join user in _context.Users.AsNoTracking()
                on profile.OwnerUserId equals user.UserId

            where profile.OwnerUserId == ownerUserId
                && user.IsActive
                && user.Role == UserRole.ServiceProvider

            select listing;
    }

    private IQueryable<ListingReadRow> ProjectListings(
        IQueryable<ProviderListing> query)
    {
        return query.Select(listing => new ListingReadRow
        {
            ListingId = listing.ListingId,
            ProviderId = listing.ProviderId,
            CategoryId = listing.CategoryId,
            AttractionId = listing.AttractionId,
            ListingType = listing.ListingType,
            Title = listing.Title,
            Description = listing.Description,
            LocationLabel = listing.LocationLabel,
            Latitude = listing.Latitude,
            Longitude = listing.Longitude,
            PriceMin = listing.PriceMin,
            PriceMax = listing.PriceMax,
            CurrencyCode = listing.CurrencyCode,
            Status = listing.Status,
            RowVersion = listing.RowVersion,
            UpdatedAt = listing.UpdatedAt,

            ReviewFeedback = _context.ListingReviewDecisions
                .AsNoTracking()
                .Where(review =>
                    review.ListingId == listing.ListingId)
                .OrderByDescending(review => review.CreatedAt)
                .ThenByDescending(review => review.DecisionId)
                .Select(review => review.Reason)
                .FirstOrDefault()
        });
    }

    public async Task<ProviderListingPageDto>
        GetOwnedListingsAsync(
            Guid ownerUserId,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(page),
                "Page must be at least one.");
        }

        if (pageSize < 1 || pageSize > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                "Page size must be between 1 and 100.");
        }

        var offset = ((long)page - 1) * pageSize;

        if (offset > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(page),
                "Pagination offset exceeds the supported range.");
        }

        if (ownerUserId == Guid.Empty)
        {
            return new ProviderListingPageDto
            {
                Items = Array.Empty<ProviderListingDto>(),
                Page = page,
                PageSize = pageSize,
                TotalCount = 0
            };
        }

        // This standalone read operation uses a transaction
        // to keep the total count and page results consistent.
        var strategy = _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            // Archived = deleted by an administrator.
            var query = OwnedListings(ownerUserId).Where(listing => listing.Status != "Archived");

            var totalCount = await query.CountAsync(
                cancellationToken);

            var pageQuery = query
                .OrderByDescending(listing => listing.UpdatedAt)
                .ThenBy(listing => listing.ListingId)
                .Skip(checked((int)offset))
                .Take(pageSize);

            var rows = await ProjectListings(pageQuery)
                .ToListAsync(cancellationToken);

            var items = rows
                .Select(MapListing)
                .ToArray();

            var result = new ProviderListingPageDto
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };

            await transaction.CommitAsync(cancellationToken);

            return result;
        });
    }

    public async Task<ProviderListingDto?>
        GetOwnedListingAsync(
            Guid ownerUserId,
            Guid listingId,
            CancellationToken cancellationToken = default)
    {
        if (ownerUserId == Guid.Empty ||
            listingId == Guid.Empty)
        {
            return null;
        }

        var query = OwnedListings(ownerUserId)
            .Where(listing =>
                listing.ListingId == listingId && listing.Status != "Archived");

        var row = await ProjectListings(query)
            .SingleOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : MapListing(row);
    }

    private static ProviderListingDto MapListing(
        ListingReadRow row)
    {
        if (row.RowVersion is not { Length: 8 })
        {
            throw new InvalidOperationException(
                "Invalid persisted provider listing rowversion.");
        }

        return new ProviderListingDto
        {
            ListingId = row.ListingId,
            ProviderId = row.ProviderId,
            CategoryId = row.CategoryId,
            AttractionId = row.AttractionId,
            ListingType = row.ListingType,
            Title = row.Title,
            Description = row.Description,
            LocationLabel = row.LocationLabel,
            Latitude = (double?)row.Latitude,
            Longitude = (double?)row.Longitude,
            PriceMin = row.PriceMin,
            PriceMax = row.PriceMax,
            CurrencyCode = row.CurrencyCode,
            Status = row.Status,

            Version = Convert.ToBase64String(
                row.RowVersion),

            ReviewFeedback = row.ReviewFeedback,

            // Preserve the original instant and UTC semantics.
            UpdatedAt = row.UpdatedAt.UtcDateTime
        };
    }

    private sealed class ListingReadRow
    {
        public Guid ListingId { get; init; }

        public Guid ProviderId { get; init; }

        public Guid CategoryId { get; init; }

        public string ListingType { get; init; }
            = string.Empty;

        public string Title { get; init; }
            = string.Empty;

        public string? Description { get; init; }

        public string? LocationLabel { get; init; }

        public decimal? Latitude { get; init; }

        public decimal? Longitude { get; init; }

        public decimal? PriceMin { get; init; }

        public decimal? PriceMax { get; init; }

        public string? CurrencyCode { get; init; }

        public string Status { get; init; }
            = string.Empty;

        public byte[] RowVersion { get; init; }
            = Array.Empty<byte>();

        public DateTimeOffset UpdatedAt { get; init; }

        public string? ReviewFeedback { get; init; }

        public Guid? AttractionId { get; init; }
    }
}
