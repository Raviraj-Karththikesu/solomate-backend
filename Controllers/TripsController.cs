using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.TripPlanning;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[Authorize]
[Route("api/v1/trips")]
public sealed class TripsController : ControllerBase
{
    private readonly ITripService _tripService;

    private readonly IRoutePlanningService
        _routePlanningService;

    private readonly ITripPlanningCaller _caller;

    private readonly SchedulingOptions
        _schedulingOptions;

    public TripsController(
        ITripService tripService,
        IRoutePlanningService routePlanningService,
        ITripPlanningCaller caller,
        SchedulingOptions schedulingOptions)
    {
        _tripService = tripService;

        _routePlanningService = routePlanningService;

        _caller = caller;

        _schedulingOptions = schedulingOptions;
    }

    // GET: api/v1/trips

    [HttpGet]
    public async Task<
        ActionResult<PagedResultDto<TripListItemDto>>>
        GetMyTrips(
            [FromQuery] TripListQuery query,
            CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized();
        }

        var userId =
            await _caller.ResolveTravelerUserIdAsync(
                User,
                cancellationToken);

        if (!userId.HasValue ||
            userId.Value == Guid.Empty)
        {
            return Forbid();
        }

        try
        {
            var result =
                await _tripService.GetMyTripsAsync(
                    userId.Value,
                    query,
                    cancellationToken);

            return Ok(result);
        }
        catch (ValidationException exception)
        {
            ModelState.AddModelError(
                string.Empty,
                exception.Message);

            return ValidationProblem(ModelState);
        }
    }

    // GET: api/v1/trips/{tripId}

    [HttpGet("{tripId:guid}")]
    public async Task<ActionResult<TripDetailsDto>>
        GetTripDetails(
            Guid tripId,
            CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized();
        }

        var userId =
            await _caller.ResolveTravelerUserIdAsync(
                User,
                cancellationToken);

        if (!userId.HasValue ||
            userId.Value == Guid.Empty)
        {
            return Forbid();
        }

        if (tripId == Guid.Empty)
        {
            return BadRequest(
                "TripId must not be empty.");
        }

        var result =
            await _tripService.GetTripDetailsAsync(
                userId.Value,
                tripId,
                cancellationToken);

        if (result is null)
        {
            return NotFound();
        }

        return Ok(result);
    }

    // POST: api/v1/trips/route-estimates

    [HttpPost("route-estimates")]
    public async Task<ActionResult<RouteEstimateResponse>>
        GenerateRouteEstimate(
            [FromBody] RouteEstimateRequest request,
            CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized();
        }

        var userId =
            await _caller.ResolveTravelerUserIdAsync(
                User,
                cancellationToken);

        if (!userId.HasValue ||
            userId.Value == Guid.Empty)
        {
            return Forbid();
        }

        try
        {
            var result =
                await _routePlanningService
                    .GeneratePreviewAsync(
                        request,
                        _schedulingOptions,
                        cancellationToken);

            if (result.RouteStatus == "Unavailable")
            {
                return StatusCode(
                    StatusCodes
                        .Status503ServiceUnavailable,
                    result);
            }

            if (result.ItineraryStatus == "Conflict")
            {
                return UnprocessableEntity(result);
            }

            return Ok(result);
        }
        catch (ValidationException exception)
        {
            ModelState.AddModelError(
                string.Empty,
                exception.Message);

            return ValidationProblem(ModelState);
        }
    }
}
