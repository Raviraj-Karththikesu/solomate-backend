using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Repositories.ServiceProviders;

/// <summary>
/// Provides authorized, owner-scoped listing media metadata.
/// </summary>
public sealed class ProviderMediaRepository
    : IProviderMediaRepository
{
    private readonly AppDbContext _context;

    public ProviderMediaRepository(AppDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public async Task<IReadOnlyList<ListingMediaDto>?>
        GetOwnedListingMediaAsync(
            Guid ownerUserId,
            Guid listingId,
            CancellationToken cancellationToken = default)
    {
        if (ownerUserId == Guid.Empty ||
            listingId == Guid.Empty)
        {
            return null;
        }

        var query =
            from listing in _context.ProviderListings.AsNoTracking()

            join profile in _context.ProviderProfiles.AsNoTracking()
                on listing.ProviderId equals profile.ProviderId

            join user in _context.Users.AsNoTracking()
                on profile.OwnerUserId equals user.UserId

            where listing.ListingId == listingId
                && profile.OwnerUserId == ownerUserId
                && user.IsActive
                && user.Role == UserRole.ServiceProvider

            select new
            {
                listing.ListingId,

                Items = _context.ListingMedia
                    .AsNoTracking()
                    .Where(media =>
                        media.ListingId == listing.ListingId)
                    .OrderBy(media => media.SortOrder)
                    .ThenBy(media => media.MediaId)
                    .Select(media => new ListingMediaDto
                    {
                        MediaId = media.MediaId,
                        ListingId = media.ListingId,
                        MediaType = media.MediaType,
                        SortOrder = media.SortOrder
                    })
                    .ToList()
            };

        var result = await query
            .AsSingleQuery()
            .SingleOrDefaultAsync(cancellationToken);

        return result?.Items;
    }
}
