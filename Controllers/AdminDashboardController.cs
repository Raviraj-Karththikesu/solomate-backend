
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[Route("api/v1/admin/dashboard")]
[Authorize(Roles = nameof(UserRole.SystemAdministrator))]
public sealed class AdminDashboardController : ControllerBase
{
    private readonly IAdminDashboardService _service;

    public AdminDashboardController(
        IAdminDashboardService service)
    {
        _service = service;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<DashboardSummaryDto>>>
        GetSummary(CancellationToken cancellationToken)
    {
        var summary = await _service
            .GetSummaryAsync(cancellationToken);

        return Ok(
            ApiResponse<DashboardSummaryDto>
                .Succeeded(
                    summary,
                    "Dashboard summary retrieved successfully."));
    }
}
