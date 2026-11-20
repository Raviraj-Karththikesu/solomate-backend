
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IAdminUserService
{
    Task<PagedResult<UserSummary>> GetUsersAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<UserAdminDto> GetUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
