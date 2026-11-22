using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IAdminAuditService
{
    Task<(IReadOnlyList<AuditEventDto> Items, int TotalCount)>
        GetAuditEventsAsync(
            ClaimsPrincipal principal,
            AdminAuditListQuery query,
            CancellationToken cancellationToken = default);
}