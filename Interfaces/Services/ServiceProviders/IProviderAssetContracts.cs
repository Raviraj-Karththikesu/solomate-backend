using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Services.ServiceProviders;

/// <summary>
/// Private object storage for provider media and verification evidence (Task 08 DF-03).
/// Keys are server-generated and never returned to clients; no public URLs are produced here.
/// </summary>
public interface IProviderFileStorage
{
    bool IsConfigured { get; }

    Task PutAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken);

    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);
}

public enum ProviderFileScanVerdict
{
    Clean = 1,
    Infected = 2,
    Unavailable = 3
}

/// <summary>Malware scanning (responsibility and product pending approval, Task 08 section 11).</summary>
public interface IProviderFileScanner
{
    bool IsConfigured { get; }

    Task<ProviderFileScanVerdict> ScanAsync(Stream content, CancellationToken cancellationToken);
}

/// <summary>Validated upload input; the stream is read once and capped by policy.</summary>
public sealed record ProviderUpload(string FileName, string DeclaredContentType, long DeclaredLength, Stream Content);

public interface IProviderAssetService
{
    Task<ProviderMediaMutationResponse> AddListingMediaAsync(Guid authenticatedUserId, Guid listingId,
        string expectedVersion, ProviderUpload upload, CancellationToken cancellationToken = default);

    Task<ProviderListingVersionResponse> RemoveListingMediaAsync(Guid authenticatedUserId, Guid listingId, Guid mediaId,
        string expectedVersion, CancellationToken cancellationToken = default);

    Task<ProviderDocumentMutationResponse> AddDocumentAsync(Guid authenticatedUserId, string expectedProfileVersion,
        string documentType, DateTimeOffset? expiresAt, ProviderUpload upload, CancellationToken cancellationToken = default);
}
