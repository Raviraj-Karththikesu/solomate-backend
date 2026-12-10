using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class AdminDashboardService
    : IAdminDashboardService
{
    private readonly IAdminDashboardRepository _repository;

    public AdminDashboardService(
        IAdminDashboardRepository repository)
    {
        _repository = repository;
    }

    public Task<DashboardSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default) =>
        _repository.GetSummaryAsync(cancellationToken);
}
