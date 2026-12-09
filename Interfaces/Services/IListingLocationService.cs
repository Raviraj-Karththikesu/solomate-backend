namespace Solo_Mate_backend.Interfaces.Services;

/// <summary>Map pin of a provider's own listing.</summary>
public interface IListingLocationService
{
    /// <summary>Sets (both values) or clears (both null) the pin. False when the listing is not the caller's.</summary>
    Task<bool> SetAsync(Guid ownerUserId, Guid listingId, double? latitude, double? longitude,
        CancellationToken cancellationToken);
}
