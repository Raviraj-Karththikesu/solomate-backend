using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed class TripStopService : ITripStopService
{
    private readonly ITripService _tripService;

    private readonly TripStopEditPlanner _planner;

    private readonly TripWritePolicy _policy;

    public TripStopService(
        ITripService tripService,
        TripStopEditPlanner planner,
        TripWritePolicy policy)
    {
        _tripService = tripService;
        _planner = planner;
        _policy = policy;
    }

    // ADD ATTRACTION

    public Task<TripWriteResult> AddStopAsync(
        Guid userId,
        Guid tripId,
        AddTripStopRequest request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            userId,
            tripId,
            request,
            trip => _planner.AddStop(trip, request),
            cancellationToken);
    }

    // REMOVE ATTRACTION

    public Task<TripWriteResult> RemoveStopAsync(
        Guid userId,
        Guid tripId,
        RemoveTripStopRequest request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            userId,
            tripId,
            request,
            trip => _planner.RemoveStop(trip, request),
            cancellationToken);
    }

    // REORDER ATTRACTIONS

    public Task<TripWriteResult> ReorderStopsAsync(
        Guid userId,
        Guid tripId,
        ReorderTripStopsRequest request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            userId,
            tripId,
            request,
            trip => _planner.ReorderStops(trip, request),
            cancellationToken);
    }

    // COMMON ATTRACTION EDITING WORKFLOW

    private async Task<TripWriteResult> ExecuteAsync(
        Guid userId,
        Guid tripId,
        TripStopEditRequest request,
        Func<TripDetailsDto, UpdateTripRequest> buildUpdate,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty)
        {
            throw new ValidationException(
                "A valid traveler identifier is required.");
        }

        if (tripId == Guid.Empty)
        {
            throw new ValidationException(
                "TripId must not be empty.");
        }

        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        if (request.RowVersion is null ||
            request.RowVersion.Length != 8)
        {
            throw new ValidationException(
                "RowVersion must contain exactly 8 bytes.");
        }

        // Retrieve an existing owned trip.

        var trip =
            await _tripService.GetTripDetailsAsync(
                userId,
                tripId,
                cancellationToken);

        if (trip is null)
        {
            return new TripWriteResult(
                TripWriteOutcome.NotFound);
        }

        // Reject outdated requests.

        if (!trip.RowVersion.SequenceEqual(
                request.RowVersion))
        {
            return new TripWriteResult(
                TripWriteOutcome.ConcurrencyConflict);
        }

        // Enforce approved trip editing permissions.

        if (!_policy.EditableStatuses.Contains(
                trip.Status,
                StringComparer.Ordinal))
        {
            return new TripWriteResult(
                TripWriteOutcome.InvalidState);
        }

        // Preserve the existing repository policy gate.

        if (!_policy.AllowReplaceItineraryChildren)
        {
            return new TripWriteResult(
                TripWriteOutcome.InvalidState);
        }

        UpdateTripRequest updatedRequest;

        try
        {
            // Apply Add, Remove or Reorder operation.

            updatedRequest = buildUpdate(trip);
        }
        catch (TripStopEditConflictException)
        {
            return new TripWriteResult(
                TripWriteOutcome.ConcurrencyConflict);
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Reuse the complete trip update workflow.
        //
        // This includes:
        // 1. Ownership verification.
        // 2. Catalogue validation.
        // 3. Route recalculation.
        // 4. Itinerary scheduling.
        // 5. Stable itinerary synchronization.
        // 6. Atomic database persistence.
        // 7. RowVersion concurrency protection.

        return await _tripService.UpdateTripAsync(
            userId,
            tripId,
            updatedRequest,
            cancellationToken);
    }
}
