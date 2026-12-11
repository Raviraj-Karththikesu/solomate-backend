using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IAdminProviderService
{
    Task<PagedResult<AdminProviderDto>> ListAsync(ClaimsPrincipal principal, AdminProviderQuery query, CancellationToken ct);
    Task<AdminProviderDto> GetAsync(ClaimsPrincipal principal, Guid id, CancellationToken ct);
    Task<AdminProviderDto> ReviewAsync(ClaimsPrincipal principal, Guid id, AdminProviderReviewRequest request, CancellationToken ct);
    Task<AdminProviderDto> SetStatusAsync(ClaimsPrincipal principal, Guid id, AdminProviderStatusRequest request, CancellationToken ct);
}
