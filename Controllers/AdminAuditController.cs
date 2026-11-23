using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

[NonController, ApiController, AdminError]
[Route("api/v1/admin/audit-events")]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminAuditController(IAdminAuditService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AdminAuditPageDto>> GetAuditEvents(
        [FromQuery] AdminAuditListQuery query, CancellationToken cancellationToken)
    {
        var (items, count) = await service.GetAuditEventsAsync(User, query, cancellationToken);
        return Ok(new AdminAuditPageDto { Items = items, TotalCount = count, Page = query.Page, PageSize = query.PageSize });
    }
}
