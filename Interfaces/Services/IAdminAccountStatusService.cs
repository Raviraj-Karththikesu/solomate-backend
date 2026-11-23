using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IAdminAccountStatusService
{
    Task<UserAdminDto> ChangeAsync(ClaimsPrincipal principal, Guid targetId, UserStatusRequest request,
        CancellationToken cancellationToken);
}
