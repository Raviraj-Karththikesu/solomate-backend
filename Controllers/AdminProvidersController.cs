using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

[NonController, ApiController, AdminError]
[Route("api/v1/admin/provider-profiles")]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminProvidersController(IAdminProviderService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AdminProviderDto>> List([FromQuery] AdminProviderQuery query, CancellationToken ct) =>
        service.ListAsync(User, query, ct);

    [HttpGet("{id:guid}")]
    public Task<AdminProviderDto> Get(Guid id, CancellationToken ct) => service.GetAsync(User, id, ct);

    [HttpPost("{id:guid}/review")]
    public Task<AdminProviderDto> Review(Guid id, [FromBody] AdminProviderReviewRequest request, CancellationToken ct) =>
        service.ReviewAsync(User, id, request, ct);
}
