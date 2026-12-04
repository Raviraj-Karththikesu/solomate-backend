using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.TripPlanning;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[Authorize]
[Route("api/v1/trips/{tripId:guid}/stops")]
public sealed class TripStopsController : ControllerBase
{
    private readonly ITripStopService _stopService;

    private readonly ITripPlanningCaller _caller;

    public TripStopsController(
        ITripStopService stopService,
        ITripPlanningCaller caller)
    {
        _stopService = stopService;
        _caller = caller;
    }

    // POST: api/v1/trips/{tripId}/stops

    [HttpPost]
    public Task<IActionResult> AddStop(
        Guid tripId,
        [FromBody] AddTripStopRequest request,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            userId => _stopService.AddStopAsync(
                userId,
                tripId,
                request,
                cancellationToken),
            tripId,
            "Attraction added successfully.",
            cancellationToken);
    }

    // DELETE: api/v1/trips/{tripId}/stops/{stopId}

    [HttpDelete("{stopId:guid}")]
    public Task<IActionResult> RemoveStop(
        Guid tripId,
        Guid stopId,
        [FromBody] TripLifecycleRequest request,
        CancellationToken cancellationToken)
    {
        var removeRequest =
            new RemoveTripStopRequest
            {
                TripStopId = stopId,

                RowVersion = request.RowVersion
            };

        return ExecuteAsync(
            userId => _stopService.RemoveStopAsync(
                userId,
                tripId,
                removeRequest,
                cancellationToken),
            tripId,
            "Attraction removed successfully.",
            cancellationToken);
    }

    // PUT: api/v1/trips/{tripId}/stops/reorder

    [HttpPut("reorder")]
    public Task<IActionResult> ReorderStops(
        Guid tripId,
        [FromBody] ReorderTripStopsRequest request,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            userId => _stopService.ReorderStopsAsync(
                userId,
                tripId,
                request,
                cancellationToken),
            tripId,
            "Attractions reordered successfully.",
            cancellationToken);
    }

    public sealed class ProgressRequest
    {
        [Required] public string? Status { get; init; }
        [Required, MinLength(8), MaxLength(8)] public byte[]? RowVersion { get; init; }
    }

    // PUT api/v1/trips/{tripId}/stops/{stopId}/progress
    [HttpPut("{stopId:guid}/progress")]
    public async Task<IActionResult> UpdateProgress(Guid tripId, Guid stopId,
        [FromBody] ProgressRequest request, [FromServices] AppDbContext db,
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true) return Unauthorized();
        var userId = await _caller.ResolveTravelerUserIdAsync(User, cancellationToken);
        if (userId is not Guid traveler || traveler == Guid.Empty) return Forbid();
        if (!TripProgressWriter.IsAction(request.Status) || request.RowVersion is not { Length: 8 })
            return BadRequest(new { message = "Invalid progress status or row version." });
        var result = await TripProgressWriter.WriteAsync(db, traveler, tripId, stopId,
            request.Status!, request.RowVersion, cancellationToken);
        return result.StatusCode switch
        {
            200 => Ok(new { tripId, stopId, status = request.Status, rowVersion = result.RowVersion }),
            404 => NotFound(),
            409 => Conflict(new { message = "Trip progress changed or this stop cannot be updated. Reload the trip." }),
            _ => BadRequest()
        };
    }

    // COMMON HTTP RESPONSE HANDLING

    private async Task<IActionResult> ExecuteAsync(
        Func<Guid, Task<TripWriteResult>> operation,
        Guid tripId,
        string successMessage,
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

        if (userId is not Guid travelerId ||
            travelerId == Guid.Empty)
        {
            return Forbid();
        }

        try
        {
            var result =
                await operation(travelerId);

            switch (result.Outcome)
            {
                case TripWriteOutcome.Success:

                    if (result.TripId != tripId ||
                        result.RowVersion is null ||
                        result.RowVersion.Length != 8)
                    {
                        throw new InvalidOperationException(
                            "Invalid attraction editing result.");
                    }

                    return Ok(new
                    {
                        tripId = result.TripId,

                        rowVersion = result.RowVersion,

                        message = successMessage,

                        warnings = result.Warnings
                    });

                case TripWriteOutcome.NotFound:

                    return NotFound();

                case TripWriteOutcome.ConcurrencyConflict:

                    return Conflict(new
                    {
                        message =
                            "The trip has changed. " +
                            "Reload the itinerary and try again."
                    });

                case TripWriteOutcome.InvalidState:

                    return Conflict(new
                    {
                        message =
                            "Attraction editing is not permitted " +
                            "in the current trip state."
                    });

                default:

                    throw new InvalidOperationException(
                        "Unknown attraction editing outcome.");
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
                    "The itinerary was not updated. " +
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
