
namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminDashboardRepository
{
    Task<int> CountUsersAsync(
        CancellationToken cancellationToken = default);
}
