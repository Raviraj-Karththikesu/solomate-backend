using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ServiceProviders;

namespace Solo_Mate_backend.Repositories.ServiceProviders;

public sealed class ProviderAssetMutationRepository(AppDbContext context) : IProviderAssetMutationRepository
{
    public Task<Guid> RequireMediaEditableAsync(Guid authenticatedUserId, Guid listingId, string expectedVersion,
        int maximumMediaPerListing, CancellationToken cancellationToken = default) =>
        ProviderMutationTransaction.ExecuteAsync(context, async (db, token) =>
        {
            var (profile, listing, _) = await RequireEditableListingAsync(db, authenticatedUserId, listingId, expectedVersion, token);
            await RequireCapacityAsync(db, listing.ListingId, maximumMediaPerListing, token);
            return profile.ProviderId;
        }, cancellationToken);

    public Task<ProviderMediaMutationResponse> AddMediaAsync(Guid authenticatedUserId, Guid listingId, string expectedVersion,
        string mediaType, string storageKey, int maximumMediaPerListing, CancellationToken cancellationToken = default) =>
        ProviderMutationTransaction.ExecuteAsync(context, async (db, token) =>
        {
            var (_, listing, expected) = await RequireEditableListingAsync(db, authenticatedUserId, listingId, expectedVersion, token);
            await RequireCapacityAsync(db, listing.ListingId, maximumMediaPerListing, token);
            // A new photo on a live listing is seen by an administrator before travelers see it.
            if (listing.Status == "Published") listing.Status = "PendingReview";
            var next = (await db.ListingMedia.Where(m => m.ListingId == listing.ListingId)
                .MaxAsync(m => (int?)m.SortOrder, token) ?? -1) + 1;
            var media = new ListingMedia
            {
                ListingId = listing.ListingId, StorageKey = storageKey, MediaType = mediaType, SortOrder = next
            };
            db.ListingMedia.Add(media);
            var version = await BumpListingAsync(db, listing, expected, token);
            return new ProviderMediaMutationResponse
            {
                Media = new ListingMediaDto
                {
                    MediaId = media.MediaId, ListingId = media.ListingId, MediaType = media.MediaType, SortOrder = media.SortOrder
                },
                ListingVersion = version
            };
        }, cancellationToken);

    public Task<(ProviderListingVersionResponse Response, string StorageKey)> RemoveMediaAsync(Guid authenticatedUserId,
        Guid listingId, Guid mediaId, string expectedVersion, CancellationToken cancellationToken = default) =>
        ProviderMutationTransaction.ExecuteAsync(context, async (db, token) =>
        {
            var (_, listing, expected) = await RequireEditableListingAsync(db, authenticatedUserId, listingId, expectedVersion, token);
            var media = await db.ListingMedia.AsTracking()
                .SingleOrDefaultAsync(m => m.MediaId == mediaId && m.ListingId == listing.ListingId, token)
                ?? throw new ProviderOperationException(ProviderOperationError.NotFound, "Media not found.");
            var key = media.StorageKey;
            db.ListingMedia.Remove(media);
            var version = await BumpListingAsync(db, listing, expected, token);
            return (new ProviderListingVersionResponse { ListingId = listing.ListingId, ListingVersion = version }, key);
        }, cancellationToken);

    public Task<Guid> RequireDocumentUploadAllowedAsync(Guid authenticatedUserId, string expectedProfileVersion,
        CancellationToken cancellationToken = default) =>
        ProviderMutationTransaction.ExecuteAsync(context, async (db, token) =>
        {
            var (profile, _) = await RequireEditableProfileAsync(db, authenticatedUserId, expectedProfileVersion, token);
            return profile.ProviderId;
        }, cancellationToken);

    public Task<ProviderDocumentMutationResponse> AddDocumentAsync(Guid authenticatedUserId, string expectedProfileVersion,
        string documentType, DateTimeOffset? expiresAt, string storageKey, CancellationToken cancellationToken = default) =>
        ProviderMutationTransaction.ExecuteAsync(context, async (db, token) =>
        {
            var (profile, expected) = await RequireEditableProfileAsync(db, authenticatedUserId, expectedProfileVersion, token);
            var document = new ProviderDocument
            {
                ProviderId = profile.ProviderId, DocumentType = documentType, StorageKey = storageKey,
                ExpiresAt = expiresAt?.ToUniversalTime()
            };
            db.ProviderDocuments.Add(document);
            db.Entry(profile).Property(p => p.RowVersion).OriginalValue = expected;
            profile.UpdatedAt = Timestamp(profile.UpdatedAt);
            await db.SaveChangesAsync(token);
            return new ProviderDocumentMutationResponse
            {
                Document = new ProviderDocumentDto
                {
                    DocumentId = document.DocumentId, ProviderId = document.ProviderId, DocumentType = document.DocumentType,
                    ExpiresAt = document.ExpiresAt?.UtcDateTime
                },
                ProfileVersion = NewVersion(expected, profile.RowVersion)
            };
        }, cancellationToken);

    // Approved provider, owned listing that is not rejected or suspended, current version.
    private static async Task<(ProviderProfile Profile, ProviderListing Listing, byte[] Expected)> RequireEditableListingAsync(
        AppDbContext db, Guid userId, Guid listingId, string expectedVersion, CancellationToken token)
    {
        if (listingId == Guid.Empty)
            throw new ProviderOperationException(ProviderOperationError.InvalidInput, "A valid listing ID is required.");
        var profile = await ProviderMutationAccess.RequireOwnedProfileAsync(db, userId, token);
        var listing = await db.ProviderListings.AsTracking()
            .SingleOrDefaultAsync(l => l.ListingId == listingId && l.ProviderId == profile.ProviderId, token)
            ?? throw new ProviderOperationException(ProviderOperationError.NotFound, "Listing not found.");
        var expected = ProviderConcurrencyRules.RequireMatch(expectedVersion, listing.RowVersion);
        ProviderListingMutationPolicy.RequireMediaChangeAllowed(profile.Status, listing.Status);
        return (profile, listing, expected);
    }

    // Evidence may be added while the profile is editable (Draft / ChangesRequested).
    private static async Task<(ProviderProfile Profile, byte[] Expected)> RequireEditableProfileAsync(
        AppDbContext db, Guid userId, string expectedVersion, CancellationToken token)
    {
        var profile = await ProviderMutationAccess.RequireOwnedProfileAsync(db, userId, token);
        var expected = ProviderConcurrencyRules.RequireMatch(expectedVersion, profile.RowVersion);
        ProviderProfileMutationPolicy.RequireUpdateAllowed(profile.Status, true);
        return (profile, expected);
    }

    private static async Task RequireCapacityAsync(AppDbContext db, Guid listingId, int maximum, CancellationToken token)
    {
        if (await db.ListingMedia.CountAsync(m => m.ListingId == listingId, token) >= maximum)
            throw new ProviderOperationException(ProviderOperationError.Conflict, "The listing already has the maximum number of media items.");
    }

    private static async Task<string> BumpListingAsync(AppDbContext db, ProviderListing listing, byte[] expected, CancellationToken token)
    {
        db.Entry(listing).Property(l => l.RowVersion).OriginalValue = expected;
        listing.UpdatedAt = Timestamp(listing.UpdatedAt);
        await db.SaveChangesAsync(token);
        return NewVersion(expected, listing.RowVersion);
    }

    private static DateTimeOffset Timestamp(DateTimeOffset previous)
    {
        var now = DateTimeOffset.UtcNow;
        return (previous >= now ? previous.AddTicks(1) : now).ToUniversalTime();
    }

    private static string NewVersion(byte[] expected, byte[] persisted)
    {
        var encoded = ProviderConcurrencyRules.EncodePersistedVersion(persisted);
        if (expected.AsSpan().SequenceEqual(persisted))
            throw new InvalidOperationException("A persisted change did not generate a new rowversion.");
        return encoded;
    }
}
