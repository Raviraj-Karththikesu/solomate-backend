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
        Guid? attractionId = null,
        LocalLensNearPoint? near = null)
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

        IOrderedQueryable<LocalLensListingDto> ordered;
        if (near is not null)
        {
            // Flat-earth distance in degrees, scaled for longitude: exact enough to filter
            // and sort a radius of at most 50 km inside SQL. The km value is computed below.
            var lat = near.Latitude;
            var lng = near.Longitude;
            var lngScale = Math.Cos(lat * Math.PI / 180);
            var maxDegrees = near.RadiusKm / KmPerDegree;
            var maxSquared = maxDegrees * maxDegrees;

            query = query.Where(x => x.Latitude != null && x.Longitude != null
                && x.Latitude >= lat - maxDegrees && x.Latitude <= lat + maxDegrees
                && (x.Latitude - lat) * (x.Latitude - lat)
                   + (x.Longitude - lng) * lngScale * (x.Longitude - lng) * lngScale <= maxSquared);
            ordered = query.OrderBy(x => (x.Latitude - lat) * (x.Latitude - lat)
                                         + (x.Longitude - lng) * lngScale * (x.Longitude - lng) * lngScale);
        }
        else
        {
            ordered = query.OrderByDescending(x => x.UpdatedAt);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await ordered
            .ThenBy(x => x.ListingId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        if (near is not null)
        {
            foreach (var item in items)
            {
                item.DistanceKm = Math.Round(
                    DistanceKm(near.Latitude, near.Longitude, item.Latitude!.Value, item.Longitude!.Value), 2);
            }
        }

        await FillMediaIdsAsync(items, cancellationToken);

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

    public async Task<LocalLensListingDto?> GetPublishedAsync(
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        var listing = await Visible().FirstOrDefaultAsync(x => x.ListingId == listingId, cancellationToken);
        if (listing is not null)
        {
            await FillMediaIdsAsync([listing], cancellationToken);
        }

        return listing;
    }

    private const double KmPerDegree = 111.32;

    /// <summary>Great-circle distance in km.</summary>
    internal static double DistanceKm(double lat1, double lng1, double lat2, double lng2)
    {
        const double earthRadiusKm = 6371.0088;
        static double Rad(double degrees) => degrees * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLng = Rad(lng2 - lng1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * earthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    // One query for the whole page; image order matches ImageMediaId.
    private async Task FillMediaIdsAsync(IReadOnlyList<LocalLensListingDto> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0) return;
        var ids = items.Select(x => x.ListingId).ToList();
        var media = await _context.ListingMedia.AsNoTracking()
            .Where(m => ids.Contains(m.ListingId) && m.MediaType.StartsWith("image/"))
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.MediaId)
            .Select(m => new { m.ListingId, m.MediaId })
            .ToListAsync(cancellationToken);
        var byListing = media.ToLookup(m => m.ListingId, m => m.MediaId);
        foreach (var item in items)
        {
            item.MediaIds = byListing[item.ListingId].ToList();
        }
    }
}
