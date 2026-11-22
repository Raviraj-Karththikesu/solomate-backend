using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Services.ServiceProviders;

/// <summary>
/// Retrieves document metadata for the authenticated,
/// active service provider's own business profile.
/// Protected storage references must not be exposed.
/// </summary>
public interface IProviderDocumentService
{
    Task<IReadOnlyList<ProviderDocumentDto>> GetOwnDocumentsAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken = default);
}
