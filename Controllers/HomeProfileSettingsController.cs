using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.DTOs.Settings;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

// Activation requires project lead approval.
[NonController]
[ApiController]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[Route("api/v1/me")]
public sealed partial class HomeProfileSettingsController : ControllerBase
{
    private readonly IHomeDashboardService _home;
    private readonly IProfileManagementService _profile;
    private readonly IUserPreferenceService _settings;
    private readonly IPersonalEmergencyContactService _contacts;
    private readonly IUserInterestService _interests;
    private readonly ISavedPlaceService _saved;

    public HomeProfileSettingsController(
        IHomeDashboardService home,
        IProfileManagementService profile,
        IUserPreferenceService settings,
        IPersonalEmergencyContactService contacts,
        IUserInterestService interests,
        ISavedPlaceService saved)
    {
        _home = home;
        _profile = profile;
        _settings = settings;
        _contacts = contacts;
        _interests = interests;
        _saved = saved;
    }

    [HttpGet("home")]
    public Task<IActionResult> GetHome(CancellationToken ct)
        => Execute(id => _home.GetDashboardAsync(id, ct));

    [HttpGet("profile/details")]
    public Task<IActionResult> GetProfile(CancellationToken ct)
        => Execute(id => _profile.GetProfileAsync(id, ct));

    [HttpPost("profile/details")]
    public Task<IActionResult> CreateProfile(
        [FromBody] CreateProfileRequest request,
        CancellationToken ct)
        => Execute(
            id => _profile.CreateProfileAsync(id, request, ct),
            StatusCodes.Status201Created);

    [HttpPut("profile/details")]
    public Task<IActionResult> UpdateProfile(
        [FromBody] UpdateProfileRequest request,
        CancellationToken ct)
        => Execute(id => _profile.UpdateProfileAsync(id, request, ct));

    [HttpGet("settings/preferences")]
    public Task<IActionResult> GetPreferences(CancellationToken ct)
        => Execute(id => _settings.GetPreferencesAsync(id, ct));

    [HttpPut("settings/preferences")]
    public Task<IActionResult> UpdatePreferences(
        [FromBody] UpdateUserPreferenceRequest request,
        CancellationToken ct)
        => Execute(id =>
            _settings.UpdatePreferencesAsync(id, request, ct));

    [HttpGet("settings/helping-mode")]
    public Task<IActionResult> GetHelpingMode(CancellationToken ct)
        => Execute(async id => new
        {
            Enabled = await _settings.GetHelpingModeEnabledAsync(id, ct)
        });

    [HttpGet("emergency-contacts")]
    public Task<IActionResult> GetContacts(CancellationToken ct)
        => Execute(id => _contacts.GetAllAsync(id, ct));

    [HttpGet("emergency-contacts/{contactId:guid}")]
    public Task<IActionResult> GetContact(
        Guid contactId, CancellationToken ct)
        => Execute(id => _contacts.GetByIdAsync(id, contactId, ct));

    [HttpPost("emergency-contacts")]
    public Task<IActionResult> CreateContact(
        [FromBody] CreateEmergencyContactRequest request,
        CancellationToken ct)
        => Execute(
            id => _contacts.CreateAsync(id, request, ct),
            StatusCodes.Status201Created);

    [HttpPut("emergency-contacts/{contactId:guid}")]
    public Task<IActionResult> UpdateContact(
        Guid contactId,
        [FromBody] UpdateEmergencyContactRequest request,
        CancellationToken ct)
        => Execute(id =>
            _contacts.UpdateAsync(id, contactId, request, ct));

    [HttpDelete("emergency-contacts/{contactId:guid}")]
    public Task<IActionResult> DeleteContact(
        Guid contactId, CancellationToken ct)
        => Execute(async id =>
        {
            await _contacts.DeleteAsync(id, contactId, ct);
            return true;
        }, StatusCodes.Status204NoContent);

    [HttpGet("interests")]
    public Task<IActionResult> GetInterests(CancellationToken ct)
        => Execute(id => _interests.GetInterestsAsync(id, ct));

    [HttpPut("interests")]
    public Task<IActionResult> UpdateInterests(
        [FromBody] UpdateTravelInterestsRequest request,
        CancellationToken ct)
        => Execute(id =>
            _interests.UpdateInterestsAsync(id, request, ct));

    [HttpGet("saved-places")]
    public Task<IActionResult> GetSavedPlaces(CancellationToken ct)
        => Execute(id => _saved.GetAllAsync(id, ct));

    [HttpPut("saved-places/{attractionId:guid}")]
    public Task<IActionResult> SavePlace(
        Guid attractionId, CancellationToken ct)
        => Execute(id => _saved.SaveAsync(id, attractionId, ct));

    [HttpDelete("saved-places/{attractionId:guid}")]
    public Task<IActionResult> RemovePlace(
        Guid attractionId, CancellationToken ct)
        => Execute(async id =>
        {
            await _saved.RemoveAsync(id, attractionId, ct);
            return true;
        }, StatusCodes.Status204NoContent);

    // Proposed module-level HTTP response mapping.
    // Final exception mapping requires lead review.
    private async Task<IActionResult> Execute<T>(
        Func<Guid, Task<T>> operation,
        int successStatus = StatusCodes.Status200OK)
    {
        if (User.Identity?.IsAuthenticated != true)
            return Unauthorized();

        if (!User.IsInRole(AuthConstants.Roles.Traveler))
            return Forbid();

        var subjects = User.FindAll(
            AuthConstants.JwtClaims.Subject).ToArray();

        if (subjects.Length != 1 ||
            !Guid.TryParseExact(subjects[0].Value, "D", out var userId) ||
            userId == Guid.Empty)
        {
            return Unauthorized();
        }

        try
        {
            var result = await operation(userId);

            if (successStatus == StatusCodes.Status204NoContent)
                return NoContent();

            return StatusCode(
                successStatus,
                ApiResponse<T>.Succeeded(
                    result,
                    "Operation completed successfully."));
        }
        catch (NotFoundException)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Resource not found.");
        }
        catch (ValidationException)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid request.");
        }
        catch (ProfileConflictException)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Profile conflict.",
                detail: "Retrieve the latest profile before retrying.");
        }
    }
}
