using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminProviderRepository
{
    Task<PagedResult<AdminProviderDto>> ListAsync(Guid actor, AdminProviderQuery query, CancellationToken ct);
    Task<AdminProviderDto?> GetAsync(Guid actor, Guid id, CancellationToken ct);
    Task<AdminProviderDto?> ReviewAsync(Guid actor, Guid id, AdminProviderReviewRequest request, CancellationToken ct);
    Task<AdminProviderDto?> SetStatusAsync(Guid actor, Guid id, AdminProviderStatusRequest request, CancellationToken ct);
}
