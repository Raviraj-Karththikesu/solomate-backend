using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

/// <summary>Announcements from administrators to every traveler's notification inbox.</summary>
[NonController, ApiController, AdminError]
[Route("api/v1/admin/announcements")]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminAnnouncementsController(IAdminAnnouncementService service) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<IReadOnlyList<AdminAnnouncementDto>>> List(CancellationToken ct) =>
        Ok(await service.ListAsync(User, ct));

    [HttpPost]
    public async Task<ActionResult<AdminAnnouncementDto>> Send(AdminAnnouncementRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await service.SendAsync(User, request, ct));
}
