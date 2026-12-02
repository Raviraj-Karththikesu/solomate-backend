using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

[NonController, ApiController, AdminError]
[Route("api/v1/admin/listings")]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminListingsController(IAdminListingService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AdminListingDto>> List([FromQuery] AdminListingQuery query, CancellationToken ct) =>
        service.ListAsync(User, query, ct);

    [HttpPost("{id:guid}/review")]
    public Task<AdminListingDto> Review(Guid id, [FromBody] AdminListingReviewRequest request, CancellationToken ct) =>
        service.ReviewAsync(User, id, request, ct);
}
