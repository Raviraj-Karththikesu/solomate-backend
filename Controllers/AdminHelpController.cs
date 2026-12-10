using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

/// <summary>Read-only Help Me monitor for system administrators.</summary>
[NonController, ApiController, AdminError]
[Route("api/v1/admin/help-requests")]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminHelpController(IAdminHelpService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminHelpRequestDto>>> List(
        [FromQuery] AdminHelpQuery query, CancellationToken ct) =>
        Ok(await service.ListAsync(User, query, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminHelpRequestDetailDto>> Get(Guid id, CancellationToken ct) =>
        Ok(await service.GetAsync(User, id, ct));
}
