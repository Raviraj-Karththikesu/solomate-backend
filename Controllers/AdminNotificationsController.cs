using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

/// <summary>The admin site's notification bell: what needs an administrator's attention.</summary>
[NonController, ApiController, AdminError]
[Route("api/v1/admin/notifications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminNotificationsController(IAdminNotificationService service) : ControllerBase
{
    /// <summary>Items from the last 7 days (or since <paramref name="since"/>), urgent help first.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdminNotificationDto>>> List(
        [FromQuery] DateTimeOffset? since, CancellationToken ct) =>
        Ok(await service.ListAsync(User, since, ct));
}
