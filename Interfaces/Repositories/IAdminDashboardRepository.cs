using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminDashboardRepository
{
    Task<int> CountUsersAsync(
        CancellationToken cancellationToken = default);

    /// <summary>The counts the dashboard shows, read in one go.</summary>
    Task<DashboardSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default);
}
