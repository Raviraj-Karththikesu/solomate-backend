using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminAccountStatusRepository
{
    Task<UserAdminDto?> ChangeAsync(Guid actor, Guid family, Guid targetId, UserStatusRequest request,
        CancellationToken cancellationToken);
}
