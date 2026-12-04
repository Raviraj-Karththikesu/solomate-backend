using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.ServiceProviders;

public sealed class ListingLocationService(ListingLocationRepository repository) : IListingLocationService
{
    public async Task<bool> SetAsync(Guid ownerUserId, Guid listingId, double? latitude, double? longitude,
        CancellationToken cancellationToken)
    {
        if (latitude.HasValue != longitude.HasValue)
            throw new ArgumentException("Send both latitude and longitude, or neither.");
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
            throw new ArgumentException("The map point is outside the valid range.");

        return await repository.SetAsync(ownerUserId, listingId,
            latitude is null ? null : Math.Round((decimal)latitude.Value, 6),
            longitude is null ? null : Math.Round((decimal)longitude.Value, 6),
            cancellationToken);
    }
}

public sealed class ListingLocationRepository(AppDbContext context)
{
    public async Task<bool> SetAsync(Guid ownerUserId, Guid listingId, decimal? latitude, decimal? longitude,
        CancellationToken cancellationToken)
    {
        var listing = await (
                from l in context.ProviderListings
                join p in context.ProviderProfiles on l.ProviderId equals p.ProviderId
                join u in context.Users on p.OwnerUserId equals u.UserId
                where l.ListingId == listingId && p.OwnerUserId == ownerUserId
                      && u.IsActive && u.Role == UserRole.ServiceProvider
                select l)
            .FirstOrDefaultAsync(cancellationToken);
        if (listing is null) return false;

        listing.Latitude = latitude;
        listing.Longitude = longitude;
        listing.UpdatedAt = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
