using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

/// <summary>
/// Read-only provider profile persistence contract.
/// Results must be restricted to the specified owner.
/// </summary>
public interface IProviderProfileRepository
{
    Task<ProviderProfileDto?> GetByOwnerUserIdAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);
}
