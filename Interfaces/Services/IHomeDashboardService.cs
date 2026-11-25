using Solo_Mate_backend.DTOs.Home;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IHomeDashboardService
{
    Task<HomeDashboardResponse> GetDashboardAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);
}
