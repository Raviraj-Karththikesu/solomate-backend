
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[AdminError]
[Route("api/v1/admin/users")]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminUsersController : ControllerBase
{
    private readonly IAdminUserService _service;

    public AdminUsersController(
        IAdminUserService service)
    {
        _service = service;
    }

    [HttpPatch("{userId:guid}/status")]
    public async Task<ActionResult<ApiResponse<UserAdminDto>>> ChangeStatus(
        Guid userId, [FromBody] UserStatusRequest request, [FromServices] IAdminAccountStatusService status,
        CancellationToken cancellationToken)
    {
        var user = await status.ChangeAsync(User, userId, request, cancellationToken);
        return Ok(ApiResponse<UserAdminDto>.Succeeded(user, "Account status updated."));
    }

    [HttpGet]
    public async Task<ActionResult<
        ApiResponse<PagedResult<UserSummary>>>> GetUsers(
        [FromQuery] AdminUserListQuery filter,
        CancellationToken cancellationToken)
    {
        var users = await _service.GetUsersAsync(
            filter,
            cancellationToken);

        return Ok(
            ApiResponse<PagedResult<UserSummary>>
                .Succeeded(
                    users,
                    "Users retrieved successfully."));
    }

    [HttpGet("{userId:guid}")]
    public async Task<ActionResult<ApiResponse<UserAdminDto>>>
        GetUserById(
            Guid userId,
            CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            ModelState.AddModelError(
                nameof(userId),
                "A valid user ID is required.");

            return ValidationProblem(ModelState);
        }

        var user = await _service.GetUserByIdAsync(
            userId,
            cancellationToken);

        return Ok(
            ApiResponse<UserAdminDto>
                .Succeeded(
                    user,
                    "User retrieved successfully."));
    }
}
