using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IAdminCategoryService
{
    Task<PagedResult<AdminCategoryDto>> ListAsync(
        ClaimsPrincipal principal, AdminCategoryQuery query, CancellationToken ct);

    Task<AdminCategoryDto> GetAsync(
        ClaimsPrincipal principal, Guid id, CancellationToken ct);

    Task<AdminCategoryDto> CreateAsync(
        ClaimsPrincipal principal, AdminCategoryCreateRequest request,
        CancellationToken ct);

    Task<AdminCategoryDto> UpdateAsync(
        ClaimsPrincipal principal, Guid id, AdminCategoryUpdateRequest request,
        CancellationToken ct);

    Task<AdminCategoryDto> SetStatusAsync(
        ClaimsPrincipal principal, Guid id, AdminCategoryStatusRequest request,
        CancellationToken ct);
}
