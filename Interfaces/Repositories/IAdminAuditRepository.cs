using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminAuditRepository
{
    Task<bool> IsActiveAdministratorAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<AuditEventDto> Items, int TotalCount)>
        GetAuditEventsAsync(
            AdminAuditListQuery query,
            CancellationToken cancellationToken = default);
}