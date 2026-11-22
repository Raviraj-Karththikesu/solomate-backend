using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

/// <summary>
/// Owner-scoped dashboard persistence contract.
/// </summary>
public interface IProviderDashboardRepository
{
    Task<ProviderDashboardSummaryDto?> GetOwnedSummaryAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);
}
