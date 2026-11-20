
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[Route("api/v1/admin/users")]
[Authorize(Roles = nameof(UserRole.SystemAdministrator))]
public sealed class AdminUsersController : ControllerBase
{
    private readonly IAdminUserService _service;

    public AdminUsersController(
        IAdminUserService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<
        ApiResponse<PagedResult<UserSummary>>>> GetUsers(
        [FromQuery] string? search = null,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var users = await _service.GetUsersAsync(
            search,
            page,
            pageSize,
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
