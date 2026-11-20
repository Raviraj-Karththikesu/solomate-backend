
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminUserRepository
{
    Task<PagedResult<UserSummary>> GetUsersAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<UserAdminDto?> GetUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
