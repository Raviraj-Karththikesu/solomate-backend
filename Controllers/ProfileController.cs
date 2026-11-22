using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[Route("api/v1/me/profile")]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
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
        var subjects = User.FindAll(AuthConstants.JwtClaims.Subject).ToArray();

        if (subjects.Length != 1)
        {
            return Unauthorized();
        }

        var subject = subjects[0].Value;

        if (!Guid.TryParseExact(subject, "D", out var userId) ||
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
