using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Controllers;

[NonController]
[ApiController]
[Authorize]
[Route("api/v1/trips")]
public sealed class TripLifecycleController
    : ControllerBase
{
    private readonly ITripLifecycleService
        _lifecycleService;

    private readonly ITripPlanningCaller _caller;

    public TripLifecycleController(
        ITripLifecycleService lifecycleService,
        ITripPlanningCaller caller)
    {
        _lifecycleService = lifecycleService;
        _caller = caller;
    }

    // POST: api/v1/trips/{tripId}/start

    [HttpPost("{tripId:guid}/start")]
    public Task<IActionResult> StartTrip(
        Guid tripId,
        [FromBody] TripLifecycleRequest request,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            tripId,
            TripLifecycleOperation.Start,
            request,
            cancellationToken);
    }

    // POST: api/v1/trips/{tripId}/complete

    [HttpPost("{tripId:guid}/complete")]
    public Task<IActionResult> CompleteTrip(
        Guid tripId,
        [FromBody] TripLifecycleRequest request,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            tripId,
            TripLifecycleOperation.Complete,
            request,
            cancellationToken);
    }

    // POST: api/v1/trips/{tripId}/cancel

    [HttpPost("{tripId:guid}/cancel")]
    public Task<IActionResult> CancelTrip(
        Guid tripId,
        [FromBody] TripLifecycleRequest request,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            tripId,
            TripLifecycleOperation.Cancel,
            request,
            cancellationToken);
    }

    // DELETE: api/v1/trips/{tripId}

    [HttpDelete("{tripId:guid}")]
    public Task<IActionResult> DeleteTrip(
        Guid tripId,
        [FromBody] TripLifecycleRequest request,
        CancellationToken cancellationToken)
    {
        return ExecuteAsync(
            tripId,
            TripLifecycleOperation.Delete,
            request,
            cancellationToken);
    }

    private async Task<IActionResult> ExecuteAsync(
        Guid tripId,
        TripLifecycleOperation operation,
        TripLifecycleRequest request,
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
                await _lifecycleService.ExecuteAsync(
                    travelerId,
                    tripId,
                    operation,
                    request,
                    cancellationToken);

            switch (result.Outcome)
            {
                case TripWriteOutcome.Success:

                    if (result.TripId != tripId ||
                        result.RowVersion is null ||
                        result.RowVersion.Length != 8)
                    {
                        throw new InvalidOperationException(
                            "Invalid lifecycle result.");
                    }

                    return Ok(new
                    {
                        tripId = result.TripId,

                        rowVersion = result.RowVersion,

                        message = operation switch
                        {
                            TripLifecycleOperation.Start =>
                                "Trip started successfully.",

                            TripLifecycleOperation.Complete =>
                                "Trip completed successfully.",

                            TripLifecycleOperation.Cancel =>
                                "Trip cancelled successfully.",

                            TripLifecycleOperation.Delete =>
                                "Trip deleted successfully.",

                            _ => "Operation completed."
                        }
                    });

                case TripWriteOutcome.NotFound:

                    return NotFound();

                case TripWriteOutcome.ConcurrencyConflict:

                    return Conflict(new
                    {
                        message =
                            "The trip has changed. " +
                            "Reload it and try again."
                    });

                case TripWriteOutcome.InvalidState:

                    return Conflict(new
                    {
                        message =
                            "This operation is not permitted " +
                            "in the current trip state."
                    });

                default:

                    throw new InvalidOperationException(
                        "Unknown lifecycle outcome.");
            }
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
