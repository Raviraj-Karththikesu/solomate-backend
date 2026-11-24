using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;

namespace Solo_Mate_backend.Controllers.ServiceProviders;

// API discovery is disabled until shared authentication,
// service registration and database integration are approved.
[NonController]
[ProviderOperationExceptionFilter]
[ApiController]
[Authorize(Roles = "SERVICE_PROVIDER")]
[Route("api/v1/provider")]
public sealed class ProviderController : ControllerBase
{
    private readonly IProviderAccountService _accountService;
    private readonly IProviderProfileService _profileService;
    private readonly IProviderListingService _listingService;
    private readonly IProviderDashboardService _dashboardService;

    public ProviderController(
        IProviderAccountService accountService,
        IProviderProfileService profileService,
        IProviderListingService listingService,
        IProviderDashboardService dashboardService)
    {
        _accountService = accountService;
        _profileService = profileService;
        _listingService = listingService;
        _dashboardService = dashboardService;
    }

    private bool TryGetAuthenticatedUserId(out Guid userId)
    {
        userId = Guid.Empty;

        if (User.Identity?.IsAuthenticated != true)
            return false;

        var subjects = User.FindAll("sub").ToArray();

        return subjects.Length == 1 &&
            Guid.TryParse(subjects[0].Value, out userId) &&
            userId != Guid.Empty;
    }

    [HttpGet("account")]
    public async Task<IActionResult> GetOwnAccount(
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        var account = await _accountService.GetOwnAccountAsync(
            userId, cancellationToken);

        if (account is null)
            return Forbid();

        return Ok(
            ApiResponse<ProviderAccountResponse>.Succeeded(account));
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetOwnProfile(
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        var profile = await _profileService.GetOwnProfileAsync(
            userId, cancellationToken);

        if (profile is null)
            return NotFound();

        return Ok(
            ApiResponse<ProviderProfileDto>.Succeeded(profile));
    }

    [HttpGet("listings/{listingId:guid}")]
    public async Task<IActionResult> GetOwnListing(
        Guid listingId,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        if (listingId == Guid.Empty)
            return BadRequest();

        var listing = await _listingService.GetOwnListingAsync(
            userId, listingId, cancellationToken);

        if (listing is null)
            return NotFound();

        return Ok(
            ApiResponse<ProviderListingDto>.Succeeded(listing));
    }

    [HttpPost("me")]
    public async Task<IActionResult> CreateOwnProfile(
        [FromBody] CreateProviderProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        var profile = await _profileService
            .CreateOwnProfileAsync(
                userId, request, cancellationToken);

        return CreatedAtAction(
            nameof(GetOwnProfile),
            ApiResponse<ProviderProfileDto>.Succeeded(profile));
    }

    [HttpPatch("me")]
    public async Task<IActionResult> UpdateOwnProfile(
        [FromBody] UpdateProviderProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        var profile = await _profileService.UpdateOwnProfileAsync(
            userId, request, cancellationToken);

        return Ok(
            ApiResponse<ProviderProfileDto>.Succeeded(profile));
    }

    [HttpPost("me/submit")]
    public async Task<IActionResult> SubmitOwnProfile(
        [FromBody] SubmitProviderProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        var profile = await _profileService.SubmitOwnProfileAsync(
            userId, request, cancellationToken);

        return Ok(
            ApiResponse<ProviderProfileDto>.Succeeded(profile));
    }

    [HttpGet("listings")]
    public async Task<IActionResult> GetOwnListings(
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        if (page < 1 ||
            pageSize < 1 ||
            pageSize > 100 ||
            ((long)page - 1) * pageSize > int.MaxValue)
            return BadRequest("Invalid pagination parameters.");

        var listings = await _listingService.GetOwnListingsAsync(
            userId, page, pageSize, cancellationToken);

        return Ok(
            ApiResponse<ProviderListingPageDto>.Succeeded(listings));
    }

    [HttpPost("listings")]
    public async Task<IActionResult> CreateListing(
        [FromBody] CreateProviderListingRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        var listing = await _listingService.CreateDraftAsync(
            userId, request, cancellationToken);

        return CreatedAtAction(
            nameof(GetOwnListing),
            new { listingId = listing.ListingId },
            ApiResponse<ProviderListingDto>.Succeeded(listing));
    }

    [HttpPatch("listings/{listingId:guid}")]
    public async Task<IActionResult> UpdateOwnListing(
        Guid listingId,
        [FromBody] UpdateProviderListingRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        if (listingId == Guid.Empty)
            return BadRequest();

        var listing = await _listingService.UpdateOwnListingAsync(
            userId, listingId, request, cancellationToken);

        return Ok(
            ApiResponse<ProviderListingDto>.Succeeded(listing));
    }

    [HttpPost("listings/{listingId:guid}/submit")]
    public async Task<IActionResult> SubmitOwnListing(
        Guid listingId,
        [FromBody] SubmitListingRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        if (listingId == Guid.Empty)
            return BadRequest();

        var listing = await _listingService.SubmitOwnListingAsync(
            userId, listingId, request, cancellationToken);

        return Ok(
            ApiResponse<ProviderListingDto>.Succeeded(listing));
    }


    [HttpGet("dashboard/summary")]
    public async Task<IActionResult> GetOwnDashboardSummary(
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
            return Unauthorized();

        if (await _accountService.GetOwnAccountAsync(
            userId, cancellationToken) is null)
            return Forbid();

        var summary = await _dashboardService
            .GetOwnSummaryAsync(userId, cancellationToken);

        if (summary is null)
            return NotFound();

        return Ok(
            ApiResponse<ProviderDashboardSummaryDto>
                .Succeeded(summary));
    }

}
