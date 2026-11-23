using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.TripPlanning;

namespace Solo_Mate_backend.Services;

public sealed class TripService : ITripService
{
    private readonly ITripRepository _tripRepository;
    private readonly ITripWriteRepository _tripWriteRepository;
    private readonly TripWritePlanFactory _writePlanFactory;
    private readonly TripWriteSchedulingService _schedulingService;
    private readonly TripWritePolicy _policy;

    private static readonly string[] AllowedStatuses =
    {
        "Draft", "Saved", "InProgress", "Completed", "Cancelled"
    };

    public TripService(
        ITripRepository tripRepository,
        ITripWriteRepository tripWriteRepository,
        TripWritePlanFactory writePlanFactory,
        TripWriteSchedulingService schedulingService,
        TripWritePolicy policy)
    {
        _tripRepository = tripRepository;
        _tripWriteRepository = tripWriteRepository;
        _writePlanFactory = writePlanFactory;
        _schedulingService = schedulingService;
        _policy = policy;
    }

    // The user identifier must come from authenticated server-side context.
    public Task<IReadOnlyList<UpcomingTripSummaryDto>> GetUpcomingTripsAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        cancellationToken.ThrowIfCancellationRequested();

        var sriLankaToday = DateOnly.FromDateTime(
            DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);

        return _tripRepository.GetUpcomingTripsAsync(
            userId, sriLankaToday, cancellationToken);
    }

    public Task<PagedResultDto<TripListItemDto>> GetMyTripsAsync(
        Guid userId, TripListQuery query,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ArgumentNullException.ThrowIfNull(query);
        Validator.ValidateObject(query, new ValidationContext(query), true);

        var normalizedQuery = new TripListQuery
        {
            Status = NormalizeStatus(query.Status),
            Search = string.IsNullOrWhiteSpace(query.Search)
                ? null : query.Search.Trim(),
            Page = query.Page,
            PageSize = query.PageSize
        };

        return _tripRepository.GetByUserIdAsync(
            userId, normalizedQuery, cancellationToken);
    }

    public Task<TripDetailsDto?> GetTripDetailsAsync(
        Guid userId, Guid tripId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ValidateTripId(tripId);
        return _tripRepository.GetByIdAsync(tripId, userId, cancellationToken);
    }

    public async Task<TripWriteResult> CreateTripAsync(
        Guid userId, CreateTripRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.StartDate is DateOnly startDate)
        {
            TripDateRules.ValidateNewTripStart(startDate);
        }

        var plan = await _writePlanFactory.BuildAsync(request, cancellationToken);
        TripPlanningApprovedPolicies.ValidateDuration(plan.StartDate, plan.EndDate);
        var schedule = await _schedulingService.BuildWithWarningsAsync(plan, cancellationToken);
        var result = await _tripWriteRepository.CreateAsync(userId, plan, schedule.Days, cancellationToken);
        return result.Outcome == TripWriteOutcome.Success
            ? result with { Warnings = schedule.Warnings }
            : result;
    }

    public async Task<TripWriteResult> UpdateTripAsync(
        Guid userId, Guid tripId, UpdateTripRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ValidateTripId(tripId);
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.RowVersion is null || request.RowVersion.Length != 8)
        {
            throw new ValidationException("RowVersion must contain exactly 8 bytes.");
        }

        var existingTrip = await _tripRepository.GetByIdAsync(tripId, userId, cancellationToken);
        if (existingTrip is null)
        {
            return new TripWriteResult(TripWriteOutcome.NotFound);
        }
        if (!existingTrip.RowVersion.SequenceEqual(request.RowVersion))
        {
            return new TripWriteResult(TripWriteOutcome.ConcurrencyConflict);
        }
        if (!_policy.EditableStatuses.Contains(existingTrip.Status, StringComparer.Ordinal) ||
            !_policy.AllowReplaceItineraryChildren)
        {
            return new TripWriteResult(TripWriteOutcome.InvalidState);
        }

        var plan = await _writePlanFactory.BuildAsync(request, cancellationToken);
        TripPlanningApprovedPolicies.ValidateDuration(plan.StartDate, plan.EndDate);
        var schedule = await _schedulingService.BuildWithWarningsAsync(plan, cancellationToken);
        var result = await _tripWriteRepository.UpdateAsync(userId, tripId, plan, schedule.Days, cancellationToken);
        return result.Outcome == TripWriteOutcome.Success
            ? result with { Warnings = schedule.Warnings }
            : result;
    }

    private static string? NormalizeStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return null;
        string? matched = AllowedStatuses.FirstOrDefault(value =>
            string.Equals(value, status.Trim(), StringComparison.OrdinalIgnoreCase));
        return matched ?? throw new ValidationException("Invalid trip status.");
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ValidationException("A valid user identifier is required.");
    }

    private static void ValidateTripId(Guid tripId)
    {
        if (tripId == Guid.Empty)
            throw new ValidationException("TripId must not be empty.");
    }
}
