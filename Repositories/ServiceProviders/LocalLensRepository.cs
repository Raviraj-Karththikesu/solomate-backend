using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Repositories.ServiceProviders;

public sealed class LocalLensRepository : ILocalLensRepository
{
    public const string PublishedListing = "Published";
    public const string ApprovedProvider = "Approved";

    private readonly AppDbContext _context;

    public LocalLensRepository(AppDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    private IQueryable<LocalLensListingDto> Visible() =>
        from listing in _context.ProviderListings.AsNoTracking()
        join provider in _context.ProviderProfiles.AsNoTracking()
            on listing.ProviderId equals provider.ProviderId
        join category in _context.ServiceCategories.AsNoTracking()
            on listing.CategoryId equals category.CategoryId
        where listing.Status == PublishedListing
              && provider.Status == ApprovedProvider
              && category.IsActive
              // A deactivated provider's services are hidden until the account is active again.
              && _context.Users.Any(u => u.UserId == provider.OwnerUserId && u.IsActive)
        select new LocalLensListingDto
        {
            ListingId = listing.ListingId,
            Title = listing.Title,
            Description = listing.Description,
            ListingType = listing.ListingType,
            CategoryName = category.Name,
            CategorySlug = category.Slug,
            BusinessName = provider.BusinessName,
            LocationLabel = listing.LocationLabel,
            // The provider's own map pin, otherwise the linked catalogue place.
            Latitude = (double?)(listing.Latitude ?? _context.Attractions
                .Where(a => a.AttractionId == listing.AttractionId)
                .Select(a => (decimal?)a.Latitude)
                .FirstOrDefault()),
            Longitude = (double?)(listing.Longitude ?? _context.Attractions
                .Where(a => a.AttractionId == listing.AttractionId)
                .Select(a => (decimal?)a.Longitude)
                .FirstOrDefault()),
            AttractionId = listing.AttractionId,
            ImageMediaId = _context.ListingMedia
                .Where(media => media.ListingId == listing.ListingId
                                && media.MediaType.StartsWith("image/"))
                .OrderBy(media => media.SortOrder)
                .ThenBy(media => media.MediaId)
                .Select(media => (Guid?)media.MediaId)
                .FirstOrDefault(),
            PriceMin = listing.PriceMin,
            PriceMax = listing.PriceMax,
            CurrencyCode = listing.CurrencyCode,
            UpdatedAt = listing.UpdatedAt
        };

    public async Task<LocalLensPageDto> SearchPublishedAsync(
        string? categorySlug,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default,
        Guid? attractionId = null)
    {
        var query = Visible();

        if (attractionId.HasValue)
        {
            query = query.Where(x => x.AttractionId == attractionId);
        }

        if (!string.IsNullOrWhiteSpace(categorySlug))
        {
            var slug = categorySlug.Trim();
            query = query.Where(x => x.CategorySlug == slug);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.Title.Contains(term)
                || (x.LocationLabel != null && x.LocationLabel.Contains(term))
                || x.BusinessName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.UpdatedAt)
            .ThenBy(x => x.ListingId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new LocalLensPageDto
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            Total = total
        };
    }

    public async Task<(string StorageKey, string MediaType)?> GetPublishedMediaAsync(
        Guid listingId,
        Guid mediaId,
        CancellationToken cancellationToken = default)
    {
        var row = await (
            from media in _context.ListingMedia.AsNoTracking()
            join visible in Visible() on media.ListingId equals visible.ListingId
            where media.MediaId == mediaId && media.ListingId == listingId
                  && media.MediaType.StartsWith("image/")
            select new { media.StorageKey, media.MediaType })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : (row.StorageKey, row.MediaType);
    }

    public Task<LocalLensListingDto?> GetPublishedAsync(
        Guid listingId,
        CancellationToken cancellationToken = default) =>
        Visible().FirstOrDefaultAsync(x => x.ListingId == listingId, cancellationToken);
}
