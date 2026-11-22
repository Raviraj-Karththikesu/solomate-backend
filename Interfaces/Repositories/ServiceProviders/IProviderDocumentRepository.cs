using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

/// <summary>
/// Returns document metadata for an authorized owned profile.
/// Null indicates an unavailable owned profile.
/// An empty collection indicates an owned profile without documents.
/// </summary>
public interface IProviderDocumentRepository
{
    Task<IReadOnlyList<ProviderDocumentDto>?> GetOwnedDocumentsAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);
}
