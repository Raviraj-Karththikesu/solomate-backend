using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

/// <summary>
/// Owner-scoped media and evidence persistence. Every method re-verifies the active,
/// unrestricted provider account, ownership, lifecycle eligibility and ExpectedVersion
/// inside its own serializable transaction. Files are stored before Add* and deleted
/// after Remove* by the service; no network call happens inside a transaction.
/// </summary>
public interface IProviderAssetMutationRepository
{
    /// <summary>Read-only pre-check before storing bytes; returns the owning provider id.</summary>
    Task<Guid> RequireMediaEditableAsync(Guid authenticatedUserId, Guid listingId, string expectedVersion,
        int maximumMediaPerListing, CancellationToken cancellationToken = default);

    Task<ProviderMediaMutationResponse> AddMediaAsync(Guid authenticatedUserId, Guid listingId, string expectedVersion,
        string mediaType, string storageKey, int maximumMediaPerListing, CancellationToken cancellationToken = default);

    /// <summary>Removes the row and returns its storage key so the service can delete the object after commit.</summary>
    Task<(ProviderListingVersionResponse Response, string StorageKey)> RemoveMediaAsync(Guid authenticatedUserId,
        Guid listingId, Guid mediaId, string expectedVersion, CancellationToken cancellationToken = default);

    Task<Guid> RequireDocumentUploadAllowedAsync(Guid authenticatedUserId, string expectedProfileVersion,
        CancellationToken cancellationToken = default);

    Task<ProviderDocumentMutationResponse> AddDocumentAsync(Guid authenticatedUserId, string expectedProfileVersion,
        string documentType, DateTimeOffset? expiresAt, string storageKey, CancellationToken cancellationToken = default);
}
