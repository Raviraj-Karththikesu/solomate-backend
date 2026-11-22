using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Services.ServiceProviders;

/// <summary>
/// Returns dashboard information restricted to
/// the authenticated and active service provider.
/// </summary>
public interface IProviderDashboardService
{
    Task<ProviderDashboardSummaryDto?> GetOwnSummaryAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken = default);
}
