using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;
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
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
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
                    StatusCodes.Status503ServiceUnavailable,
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

    // POST: api/v1/trips

    [HttpPost]
    public Task<IActionResult> CreateTrip(
        [FromBody] CreateTripRequest request,
        CancellationToken cancellationToken)
    {
        return ExecuteWriteAsync(
            userId => _tripService.CreateTripAsync(
                userId,
                request,
                cancellationToken),
            isCreate: true,
            cancellationToken);
    }

    // PUT: api/v1/trips/{tripId}

    [HttpPut("{tripId:guid}")]
    public Task<IActionResult> UpdateTrip(
        Guid tripId,
        [FromBody] UpdateTripRequest request,
        CancellationToken cancellationToken)
    {
        return ExecuteWriteAsync(
            userId => _tripService.UpdateTripAsync(
                userId,
                tripId,
                request,
                cancellationToken),
            isCreate: false,
            cancellationToken);
    }

    private async Task<IActionResult> ExecuteWriteAsync(
        Func<Guid, Task<TripWriteResult>> operation,
        bool isCreate,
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
                await operation(userId.Value);

            switch (result.Outcome)
            {
                case TripWriteOutcome.Success:

                    if (result.TripId is not Guid tripId ||
                        tripId == Guid.Empty ||
                        result.RowVersion is null ||
                        result.RowVersion.Length != 8)
                    {
                        throw new InvalidOperationException(
                            "Invalid trip persistence result.");
                    }

                    if (isCreate)
                    {
                        return CreatedAtAction(
                            nameof(GetTripDetails),
                            new { tripId },
                            result);
                    }

                    return Ok(result);

                case TripWriteOutcome.NotFound:

                    return NotFound();

                case TripWriteOutcome.ConcurrencyConflict:

                    return Conflict(new
                    {
                        message =
                            "The trip has been modified. " +
                            "Reload it before updating."
                    });

                case TripWriteOutcome.InvalidState:

                    return Conflict(new
                    {
                        message =
                            "The operation is not permitted " +
                            "in the current trip state."
                    });

                default:

                    throw new InvalidOperationException(
                        "Unknown trip write outcome.");
            }
        }
        catch (ValidationException exception)
        {
            ModelState.AddModelError(
                string.Empty,
                exception.Message);

            return ValidationProblem(ModelState);
        }
        catch (TripScheduleUnavailableException)
        {
            return Problem(
                statusCode:
                    StatusCodes.Status503ServiceUnavailable,
                title:
                    "Road routing is unavailable.",
                detail:
                    "The trip could not be saved. " +
                    "Please try again later.");
        }
        catch (TripScheduleConflictException exception)
        {
            return Problem(
                statusCode:
                    StatusCodes.Status422UnprocessableEntity,
                title:
                    "Itinerary scheduling conflict.",
                detail: exception.Message);
        }
    }
}
