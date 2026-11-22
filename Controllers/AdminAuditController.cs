using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[Route("api/v1/admin/audit-events")]
[Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
public sealed class AdminAuditController : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(
        typeof(AdminAuditPageDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status501NotImplemented)]
    public ActionResult<AdminAuditPageDto> GetAuditEvents(
        [FromQuery] AdminAuditListQuery query,
        CancellationToken cancellationToken)
    {
        // Runtime integration requires centralized
        // schema release and project lead approval.

        return StatusCode(
            StatusCodes.Status501NotImplemented);
    }
}