using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Controllers;

[ApiController]
[Route("api/v1/me/profile")]
[Authorize(Roles = "TRAVELER")]
public sealed class ProfileController : ControllerBase
{
    private readonly IProfileService _profileService;

    public ProfileController(IProfileService profileService)
    {
        _profileService = profileService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ProfileIdentityResponse>>> GetMe(
        CancellationToken cancellationToken)
    {
        var subject = User.FindFirst("sub")?.Value;

        if (!Guid.TryParse(subject, out var userId) ||
            userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var profile = await _profileService.GetIdentityAsync(
            userId,
            cancellationToken);

        return Ok(
            ApiResponse<ProfileIdentityResponse>.Succeeded(
                profile,
                "Profile retrieved successfully."));
    }
}
