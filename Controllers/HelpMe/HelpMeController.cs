
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Services.HelpMe.Tracking;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Solo_Mate_backend.DTOs.HelpMe;
using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;
using Solo_Mate_backend.Interfaces.Services.HelpMe;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.HelpMe.Application;
using L = Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Controllers.HelpMe;

/// <summary>
/// HelpMe REST API (Task 03 section 09 routes). Traveler-only; Helping Mode is
/// a flag on the same traveler identity, not a separate role. Activated only
/// through HelpMeControllerFeatureProvider.
/// </summary>
[NonController]
[ApiController]
[Route("api/v1")]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[HelpMeProblem]
public sealed class HelpMeController(
    IHelpRequestService requests,
    IHelpOfferService offers,
    IHelpAssignmentService assignments,
    IHelpCancellationService cancellation,
    IHelpFeedbackService feedback,
    IHelperDiscoveryService discovery,
    IHelpingModeService helpingMode,
    IHelperSkillService skills,
    IHelpRequestTimelineService timeline,
    IHelpMeReferenceService reference,
    IHelpEmergencyDirectoryService emergency,
    Solo_Mate_backend.Services.HelpMe.Tracking.IHelpTrackingService tracking) : ControllerBase
{
    // ---------- Reference ----------
    [HttpGet("help/categories")]
    public ActionResult<HelpCategoriesResponseDto> GetCategories() => Ok(reference.GetCategories());

    [HttpGet("emergency-contacts")]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<IReadOnlyList<EmergencyContactResponseDto>>> GetEmergencyContacts(
        [FromQuery] string country, CancellationToken cancellationToken) =>
        Ok(await emergency.GetVerifiedContactsAsync(country, cancellationToken));

    // ---------- Requester ----------
    [HttpPost("help-requests")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<HelpRequestResponseDto>> Create([FromBody] CreateHelpRequestDto body,
        CancellationToken cancellationToken)
    {
        var created = await requests.CreateAsync(UserId(), body, cancellationToken);
        return CreatedAtAction(nameof(GetRequest), new { requestId = created.RequestId }, created);
    }

    [HttpGet("help-requests/mine")]
    public async Task<ActionResult<IReadOnlyList<HelpRequestResponseDto>>> GetMine(CancellationToken cancellationToken) =>
        Ok(await requests.GetMyRequestsAsync(UserId(), cancellationToken));

    [HttpGet("help-requests/{requestId:guid}")]
    public async Task<ActionResult<HelpRequestResponseDto>> GetRequest(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await requests.GetAsync(UserId(), requestId, cancellationToken));

    [HttpPost("help-requests/{requestId:guid}/cancel")]
    public async Task<ActionResult<HelpRequestResponseDto>> Cancel(Guid requestId, [FromBody] HelpReasonedRequestDto body,
        CancellationToken cancellationToken) =>
        Ok(await requests.CancelAsync(UserId(), new CancelHelpRequestDto
        {
            RequestId = requestId, Reason = body.Reason, ExpectedVersion = body.ExpectedVersion,
            IdempotencyKey = body.IdempotencyKey
        }, cancellationToken));

    [HttpPost("help-requests/{requestId:guid}/complete")]
    public async Task<ActionResult<HelpRequestResponseDto>> Complete(Guid requestId, [FromBody] HelpVersionedRequestDto body,
        CancellationToken cancellationToken) =>
        Ok(await requests.CompleteAsync(UserId(), new CompleteHelpRequestDto
        {
            RequestId = requestId, ExpectedVersion = body.ExpectedVersion, IdempotencyKey = body.IdempotencyKey
        }, cancellationToken));

    [HttpPost("help-requests/{requestId:guid}/feedback")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<ActionResult<HelpFeedbackResponseDto>> SubmitFeedback(Guid requestId,
        [FromBody] HelpFeedbackRequestDto body, CancellationToken cancellationToken)
    {
        var result = await feedback.SubmitAsync(UserId(), new SubmitHelpFeedbackRequestDto
        {
            RequestId = requestId, Stars = body.Stars, Comment = body.Comment, IdempotencyKey = body.IdempotencyKey
        }, cancellationToken);
        return CreatedAtAction(nameof(GetFeedback), new { requestId }, result);
    }

    [HttpGet("help-requests/{requestId:guid}/feedback")]
    public async Task<ActionResult<HelpFeedbackResponseDto>> GetFeedback(Guid requestId, CancellationToken cancellationToken) =>
        await feedback.GetAsync(UserId(), requestId, cancellationToken) is { } item
            ? Ok(item)
            : throw new HelpMeOperationException("NOT_FOUND");

    [HttpGet("help-requests/{requestId:guid}/helpers")]
    public async Task<ActionResult<IReadOnlyList<NearbyHelperResponseDto>>> DiscoverHelpers(Guid requestId,
        CancellationToken cancellationToken) =>
        Ok(await discovery.DiscoverAsync(UserId(), new DiscoverHelpersRequestDto { RequestId = requestId }, cancellationToken));

    // Discovery authorization and eligibility are exactly the existing matching policy.
    [HttpGet("help-requests/{requestId:guid}/nearby-map")]
    public async Task<IActionResult> NearbyMap(Guid requestId, [FromServices] AppDbContext db,
        [FromServices] HelpTrackingStore store, CancellationToken ct)
    {
        var userId = UserId();
        var candidates = await discovery.DiscoverAsync(userId, new DiscoverHelpersRequestDto { RequestId = requestId }, ct);
        var own = await db.HelpRequests.AsNoTracking().Where(r => r.Id == requestId && r.RequesterUserId == userId)
            .Select(r => new { r.Latitude, r.Longitude }).SingleOrDefaultAsync(ct);
        var now = DateTimeOffset.UtcNow;
        return Ok(new { center = own, helpers = candidates.Select(c => new {
            c.HelperUserId, c.DisplayName, c.ApproximateDistanceKm, area = store.GetHelperArea(c.HelperUserId, now)
        }).ToArray() });
    }

    [HttpGet("help-requests/{requestId:guid}/events")]
    public async Task<ActionResult<IReadOnlyList<HelpStatusHistoryResponseDto>>> GetEvents(Guid requestId,
        CancellationToken cancellationToken) =>
        Ok(await timeline.GetEventsAsync(UserId(), requestId, cancellationToken));

    // ---------- Helper ----------
    [HttpGet("helpers/helping-mode")]
    public async Task<ActionResult<HelpingModeResponseDto>> GetHelpingMode(CancellationToken cancellationToken) =>
        Ok(await helpingMode.GetAsync(UserId(), cancellationToken));

    [HttpPut("helpers/helping-mode")]
    public async Task<ActionResult<HelpingModeResponseDto>> UpdateHelpingMode([FromBody] UpdateHelpingModeRequestDto body,
        CancellationToken cancellationToken) =>
        Ok(await helpingMode.UpdateAsync(UserId(), body, cancellationToken));

    [HttpGet("helpers/availability")]
    public async Task<ActionResult<HelperAvailabilityResponseDto>> GetAvailability(CancellationToken cancellationToken) =>
        Ok(await helpingMode.GetAvailabilityAsync(UserId(), cancellationToken));

    /// <summary>Availability and consented location heartbeat (spec: helpers/availability + helpers/location).</summary>
    [HttpPut("helpers/availability")]
    public async Task<ActionResult<HelperAvailabilityResponseDto>> UpdateAvailability(
        [FromBody] UpdateHelperAvailabilityRequestDto body, [FromServices] HelpTrackingStore store, CancellationToken cancellationToken)
    {
        var userId = UserId();
        var result = await helpingMode.UpdateAvailabilityAsync(userId, body, cancellationToken);
        store.SetHelperArea(userId, body.Latitude, body.Longitude,
            body.IsAvailable && body.LocationSharingConsent && body.ShowApproximateArea && result.IsAvailable && result.HasUsableLocation &&
            body.LocationCapturedAt is { } captured && captured >= DateTimeOffset.UtcNow.AddSeconds(-90),
            DateTimeOffset.UtcNow);
        return Ok(result);
    }

    [HttpDelete("helpers/area")]
    public IActionResult HideHelperArea([FromServices] HelpTrackingStore store)
    {
        store.SetHelperArea(UserId(), null, null, false, DateTimeOffset.UtcNow);
        return NoContent();
    }

    [HttpGet("helpers/skills")]
    public async Task<ActionResult<HelperSkillsResponseDto>> GetSkills(CancellationToken cancellationToken) =>
        Ok(await skills.GetAsync(UserId(), cancellationToken));

    [HttpPut("helpers/skills")]
    public async Task<ActionResult<HelperSkillsResponseDto>> ReplaceSkills([FromBody] UpdateHelperSkillsRequestDto body,
        CancellationToken cancellationToken) =>
        Ok(await skills.ReplaceAsync(UserId(), body, cancellationToken));

    [HttpGet("help-offers/mine")]
    public async Task<ActionResult<IReadOnlyList<HelpOfferResponseDto>>> GetMyOffers(CancellationToken cancellationToken) =>
        Ok(await offers.GetMyPendingOffersAsync(UserId(), cancellationToken));

    [HttpGet("help-offers/{offerId:guid}")]
    public async Task<ActionResult<HelpOfferResponseDto>> GetOffer(Guid offerId, CancellationToken cancellationToken) =>
        Ok(await offers.GetAsync(UserId(), offerId, cancellationToken));

    [HttpPost("help-offers/{offerId:guid}/accept")]
    public Task<ActionResult<HelpOfferResponseDto>> Accept(Guid offerId, [FromBody] HelpVersionedRequestDto body,
        CancellationToken cancellationToken) => Respond(offerId, true, body, cancellationToken);

    [HttpPost("help-offers/{offerId:guid}/decline")]
    public Task<ActionResult<HelpOfferResponseDto>> Decline(Guid offerId, [FromBody] HelpVersionedRequestDto body,
        CancellationToken cancellationToken) => Respond(offerId, false, body, cancellationToken);

    private async Task<ActionResult<HelpOfferResponseDto>> Respond(Guid offerId, bool accept, HelpVersionedRequestDto body,
        CancellationToken cancellationToken) =>
        Ok(await offers.RespondAsync(UserId(), new RespondToHelpOfferRequestDto
        {
            OfferId = offerId, Accept = accept, ExpectedVersion = body.ExpectedVersion, IdempotencyKey = body.IdempotencyKey
        }, cancellationToken));

    [HttpGet("assignments/mine")]
    public async Task<ActionResult<IReadOnlyList<AssignmentResponseDto>>> GetMyAssignments(
        CancellationToken cancellationToken) =>
        Ok(await assignments.GetMineAsync(UserId(), cancellationToken));

    // Read-only history for the authenticated helper. Do not expose requester
    // identity, location, free-text details or comments in this new endpoint.
    [HttpGet("helpers/completed-assistance")]
    public async Task<IActionResult> CompletedAssistance([FromServices] AppDbContext db,
        [FromServices] HelpMeOperationRunner runner, CancellationToken ct)
    {
        var actor = await runner.GetActorAsync(UserId(), ct);
        var rows = await (from a in db.HelpAssignments.AsNoTracking()
                          join r in db.HelpRequests.AsNoTracking() on a.HelpRequestId equals r.Id
                          where a.HelperUserId == actor.UserId &&
                              a.Status == Solo_Mate_backend.Enums.AssignmentStatus.Completed &&
                              r.Status == Solo_Mate_backend.Enums.HelpRequestStatus.Completed
                          orderby a.CompletedAt descending, a.Id descending
                          select new
                          {
                              assignmentId = a.Id,
                              categoryCode = r.CategoryCode,
                              completedAt = a.CompletedAt,
                              stars = db.HelpFeedbacks.Where(f => f.HelpRequestId == r.Id &&
                                  f.HelperUserId == actor.UserId && f.RaterUserId == r.RequesterUserId)
                                  .Select(f => (int?)f.Stars).FirstOrDefault()
                          }).Take(20).ToListAsync(ct);
        return Ok(rows);
    }

    // The signed-in traveler's average star rating as a helper: only stars the
    // person they helped gave after the request was completed. Read-only; no
    // rater identities or comments.
    [HttpGet("helpers/rating-summary")]
    public async Task<IActionResult> RatingSummary([FromServices] AppDbContext db,
        [FromServices] HelpMeOperationRunner runner, CancellationToken ct)
    {
        var actor = await runner.GetActorAsync(UserId(), ct);
        var stars = await (from f in db.HelpFeedbacks.AsNoTracking()
                           join r in db.HelpRequests.AsNoTracking() on f.HelpRequestId equals r.Id
                           where f.HelperUserId == actor.UserId && f.RaterUserId == r.RequesterUserId
                           select f.Stars).ToListAsync(ct);
        return Ok(new
        {
            averageStars = stars.Count == 0 ? (double?)null : Math.Round(stars.Average(), 1),
            ratingCount = stars.Count
        });
    }

    [HttpGet("assignments/{assignmentId:guid}")]
    public async Task<ActionResult<AssignmentResponseDto>> GetAssignment(Guid assignmentId, CancellationToken cancellationToken) =>
        Ok(await assignments.GetAsync(UserId(), assignmentId, cancellationToken));

    [HttpPatch("assignments/{assignmentId:guid}/status")]
    public async Task<ActionResult<AssignmentResponseDto>> UpdateAssignmentStatus(Guid assignmentId,
        [FromBody] AssignmentStatusRequestDto body, CancellationToken cancellationToken)
    {
        var status = body.Status switch
        {
            "ON_THE_WAY" => L.AssignmentStatus.OnTheWay,
            "ARRIVED" => L.AssignmentStatus.Arrived,
            _ => throw new HelpMeOperationException("VALIDATION_FAILED",
                new Dictionary<string, string> { ["Status"] = "INVALID_STATUS" })
        };
        return Ok(await assignments.UpdateProgressAsync(UserId(), new UpdateAssignmentProgressRequestDto
        {
            AssignmentId = assignmentId, NewStatus = status, ExpectedVersion = body.ExpectedVersion,
            IdempotencyKey = body.IdempotencyKey
        }, cancellationToken));
    }

    /// <summary>The assigned helper publishes a live position (and route changes) while on the way.</summary>
    [HttpPut("assignments/{assignmentId:guid}/tracking")]
    public async Task<ActionResult<Solo_Mate_backend.Services.HelpMe.Tracking.HelpTrackingResponseDto>> PublishTracking(
        Guid assignmentId, [FromBody] Solo_Mate_backend.Services.HelpMe.Tracking.HelpTrackingRequestDto body,
        CancellationToken cancellationToken) =>
        Ok(await tracking.UpdateAsync(UserId(), assignmentId, body, cancellationToken));

    /// <summary>The helper or the requester reads the latest position while the helper is on the way.</summary>
    /// <summary>Assigned helper only: the traveler's exact point for in-app navigation, while assigned or on the way.</summary>
    [HttpGet("assignments/{assignmentId:guid}/destination")]
    public async Task<ActionResult<Solo_Mate_backend.Services.HelpMe.Tracking.HelpDestinationResponseDto>> GetDestination(
        Guid assignmentId, CancellationToken cancellationToken) =>
        Ok(await tracking.GetDestinationAsync(UserId(), assignmentId, cancellationToken));

    [HttpGet("assignments/{assignmentId:guid}/requester-position")]
    public async Task<IActionResult> GetRequesterPosition(Guid assignmentId, CancellationToken ct) =>
        Ok(new { position = await tracking.RequesterPositionAsync(UserId(), assignmentId, ct) });

    [HttpPut("assignments/{assignmentId:guid}/requester-position")]
    public async Task<IActionResult> SetRequesterPosition(Guid assignmentId, [FromBody] HelpRequesterLocationUpdate body, CancellationToken ct)
    {
        await tracking.SetRequesterPositionAsync(UserId(), assignmentId, body, ct);
        return NoContent();
    }

    [HttpGet("assignments/{assignmentId:guid}/tracking")]
    public async Task<ActionResult<Solo_Mate_backend.Services.HelpMe.Tracking.HelpTrackingResponseDto>> GetTracking(
        Guid assignmentId, CancellationToken cancellationToken) =>
        Ok(await tracking.GetAsync(UserId(), assignmentId, cancellationToken));

    [HttpPost("assignments/{assignmentId:guid}/withdraw")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Withdraw(Guid assignmentId, [FromBody] HelpReasonedRequestDto body,
        CancellationToken cancellationToken)
    {
        var result = await cancellation.WithdrawAssignmentAsync(UserId(), new WithdrawHelpAssignmentRequestDto
        {
            AssignmentId = assignmentId, Reason = body.Reason, ExpectedVersion = body.ExpectedVersion,
            IdempotencyKey = body.IdempotencyKey
        }, cancellationToken);
        if (!result.ShouldCommit) throw new HelpMeOperationException(result.FailureCode!);
        return NoContent();
    }

    private Guid UserId()
    {
        var subjects = User.FindAll(AuthConstants.JwtClaims.Subject).ToArray();
        return subjects.Length == 1 && Guid.TryParseExact(subjects[0].Value, "D", out var id) && id != Guid.Empty
            ? id
            : throw new HelpMeOperationException("AUTHENTICATION_REQUIRED");
    }
}

/// <summary>Maps HelpMe business failures to RFC 7807 problem+json with a stable code.</summary>
public sealed class HelpMeProblemAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.ExceptionHandled || context.Exception is not HelpMeOperationException error) return;
        var problem = new ProblemDetails
        {
            Status = error.StatusCode,
            Title = error.StatusCode switch
            {
                400 => "Invalid HelpMe request", 401 => "Authentication required", 403 => "Access denied",
                404 => "Resource not found", 410 => "Offer expired", 503 => "Service unavailable",
                _ => "HelpMe request conflict"
            },
            Instance = context.HttpContext.Request.Path
        };
        problem.Extensions["code"] = error.Code;
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        if (error.Errors is { Count: > 0 }) problem.Extensions["errors"] = error.Errors;

        var result = new ObjectResult(problem) { StatusCode = error.StatusCode };
        result.ContentTypes.Add("application/problem+json");
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        context.Result = result;
        context.ExceptionHandled = true;
    }
}

public sealed class HelpMeControllerFeatureProvider(bool enabled) : IApplicationFeatureProvider<ControllerFeature>
{
    private static readonly TypeInfo Controller = typeof(HelpMeController).GetTypeInfo();

    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        feature.Controllers.Remove(Controller);
        if (enabled) feature.Controllers.Add(Controller);
    }
}


