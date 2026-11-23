using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminCategoryRepository
{
    Task<PagedResult<AdminCategoryDto>> ListAsync(
        Guid actor, AdminCategoryQuery query, CancellationToken ct);

    Task<AdminCategoryDto?> GetAsync(
        Guid actor, Guid id, CancellationToken ct);

    Task<AdminCategoryDto> CreateAsync(
        Guid actor, AdminCategoryCreateRequest request, CancellationToken ct);

    Task<AdminCategoryDto> UpdateAsync(
        Guid actor, Guid id, AdminCategoryUpdateRequest request,
        CancellationToken ct);

    Task<AdminCategoryDto> SetStatusAsync(
        Guid actor, Guid id, AdminCategoryStatusRequest request,
        CancellationToken ct);
}
