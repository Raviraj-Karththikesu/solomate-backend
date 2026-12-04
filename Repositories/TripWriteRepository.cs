using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.TripPlanning;
using Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

namespace Solo_Mate_backend.Repositories;

public sealed class TripWriteRepository
    : ITripWriteRepository
{
    private readonly AppDbContext _context;
    private readonly TripWritePolicy _policy;

    public TripWriteRepository(
        AppDbContext context,
        TripWritePolicy policy)
    {
        _context = context;
        _policy = policy;
    }

    public Task<TripWriteResult> CreateAsync(
        Guid travelerUserId,
        TripWritePlan plan,
        IReadOnlyList<TripWriteDaySchedule> schedule,
        CancellationToken cancellationToken = default)
    {
        return WriteAsync(
            travelerUserId,
            null,
            plan,
            schedule,
            cancellationToken);
    }

    public Task<TripWriteResult> UpdateAsync(
        Guid travelerUserId,
        Guid tripId,
        TripWritePlan plan,
        IReadOnlyList<TripWriteDaySchedule> schedule,
        CancellationToken cancellationToken = default)
    {
        if (tripId == Guid.Empty)
        {
            throw new ValidationException(
                "TripId must not be empty.");
        }

        return WriteAsync(
            travelerUserId,
            tripId,
            plan,
            schedule,
            cancellationToken);
    }

    private async Task<TripWriteResult> WriteAsync(
        Guid travelerUserId,
        Guid? tripId,
        TripWritePlan plan,
        IReadOnlyList<TripWriteDaySchedule> schedule,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(schedule);

        cancellationToken.ThrowIfCancellationRequested();

        if (travelerUserId == Guid.Empty)
        {
            throw new ValidationException(
                "Invalid traveler identifier.");
        }

        if (_context.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException(
                "The database context contains pending changes.");
        }

        ValidatePolicy();

        string travelMode =
            ValidatePlan(plan, schedule);

        if (tripId.HasValue &&
            (plan.ExpectedVersion is null ||
             plan.ExpectedVersion.Count != 8))
        {
            throw new ValidationException(
                "An eight-byte expected version is required.");
        }

        if (!tripId.HasValue)
        {
            TripDateRules.ValidateNewTripStart(plan.StartDate);
        }

        if (!tripId.HasValue &&
            plan.ExpectedVersion is not null)
        {
            throw new ValidationException(
                "A new trip must not contain an expected version.");
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            // Acquire one transaction-scoped write lock per traveler before any SQL reads.
            await AcquireTravelerWriteLockAsync(travelerUserId, cancellationToken);

            // Recheck the authenticated account.

            bool validTraveler =
                await _context.Users
                    .AsNoTracking()
                    .AnyAsync(user =>
                        user.UserId == travelerUserId &&
                        user.IsActive &&
                        user.Role == UserRole.Traveler &&
                        !_context.Set<AccountRestriction>()
                            .Any(restriction =>
                                restriction.UserId == user.UserId &&
                                restriction.EndedAt == null),
                        cancellationToken);

            if (!validTraveler)
            {
                return new TripWriteResult(
                    TripWriteOutcome.NotFound);
            }

            Trip trip;

            var now = DateTimeOffset.UtcNow;

            if (tripId.HasValue)
            {
                // Find only an existing owned trip.

                var existingTrip =
                    await _context.Trips
                        .AsTracking()
                        .SingleOrDefaultAsync(t =>
                            t.TripId == tripId.Value &&
                            t.UserId == travelerUserId &&
                            !t.IsDeleted,
                            cancellationToken);

                if (existingTrip is null)
                {
                    return new TripWriteResult(
                        TripWriteOutcome.NotFound);
                }

                trip = existingTrip;

                // Reject stale update requests.

                if (!trip.RowVersion.SequenceEqual(
                    plan.ExpectedVersion!))
                {
                    return new TripWriteResult(
                        TripWriteOutcome.ConcurrencyConflict);
                }

                // Enforce approved edit permissions.

                if (!_policy.EditableStatuses.Contains(
                    trip.Status,
                    StringComparer.Ordinal))
                {
                    return new TripWriteResult(
                        TripWriteOutcome.InvalidState);
                }

                if (!_policy.AllowReplaceItineraryChildren)
                {
                    return new TripWriteResult(
                        TripWriteOutcome.InvalidState);
                }

                // General itinerary editing is restricted to planning-only stops.
                // Preserve any historical or non-pending activity, including
                // an inconsistent legacy Saved/Draft trip, by failing closed.
                bool hasHistoricalActivity = await _context.TripStops
                    .AsNoTracking()
                    .AnyAsync(stop => stop.TripId == trip.TripId &&
                        stop.StopStatus != "Pending", cancellationToken);

                if (hasHistoricalActivity)
                {
                    return new TripWriteResult(TripWriteOutcome.InvalidState);
                }

                // Apply EF Core concurrency protection.

                _context.Entry(trip)
                    .Property(t => t.RowVersion)
                    .OriginalValue =
                        plan.ExpectedVersion!.ToArray();
            }
            else
            {
                trip = new Trip
                {
                    TripId = Guid.NewGuid(),

                    UserId = travelerUserId,

                    Status =
                        _policy.InitialTripStatus,

                    CreatedAtUtc = now,

                    IsDeleted = false,

                    DeletedAtUtc = null
                };
            }

            // Revalidate catalogue references inside
            // the database transaction.

            await ValidateCatalogueAsync(plan, cancellationToken);
            await RegisterGoogleReferencesAsync(plan, cancellationToken);

            // Update the parent trip record.

            trip.Title = plan.Title.Trim();

            trip.DistrictId = plan.DistrictId;

            trip.StartDate = plan.StartDate;

            trip.EndDate = plan.EndDate;

            trip.TravelMode = travelMode;

            // Store coordinate snapshots in the trip.
            // Never insert private coordinates into Locations.

            trip.StartLocationId = null;

            trip.DestinationLocationId = null;

            trip.StartLatitude =
                plan.StartPoint.Latitude;

            trip.StartLongitude =
                plan.StartPoint.Longitude;

            trip.StartLocationSource =
                plan.StartPoint.Source;

            trip.DestinationLatitude =
                plan.Destination.Latitude;

            trip.DestinationLongitude =
                plan.Destination.Longitude;

            trip.DestinationLocationSource =
                plan.Destination.Source;

            trip.UpdatedAtUtc = now;

            if (!tripId.HasValue)
            {
                _context.Trips.Add(trip);
            }
            else
            {
                // Ensure child-only edits also change
                // the parent RowVersion.

                _context.Entry(trip)
                    .Property(t => t.UpdatedAtUtc)
                    .IsModified = true;
            }

            await _context.SaveChangesAsync(
                cancellationToken);

            // Preserve retained itinerary identities during updates.
            // New trips still use the original creation path.

            if (tripId.HasValue)
            {
                await TripItinerarySynchronizer.SynchronizeAsync(
                    _context,
                    trip.TripId,
                    plan,
                    schedule,
                    _policy.InitialStopStatus,
                    allowStopRemoval:
                        _policy.AllowReplaceItineraryChildren,
                    now: now,
                    cancellationToken: cancellationToken);
            }
            else
            {
                AddItineraryChildren(
                    trip.TripId,
                    plan,
                    schedule,
                    now);
            }

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = new TripWriteResult(
                TripWriteOutcome.Success,
                trip.TripId,
                trip.RowVersion.ToArray());

            await transaction.CommitAsync(
                cancellationToken);

            return result;
        }
        catch (DbUpdateConcurrencyException)
            when (tripId.HasValue)
        {
            _context.ChangeTracker.Clear();

            return new TripWriteResult(
                TripWriteOutcome.ConcurrencyConflict);
        }
        catch
        {
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    // Serialize only Trip Planning writes from the same traveler, across SQL sessions.
    // This prevents Serializable range/read-to-write lock conversion deadlocks while
    // preserving the original caller RowVersion and all existing authorization checks.
    // The lock is scoped to the existing transaction and released on commit/rollback.
    private Task AcquireTravelerWriteLockAsync(Guid travelerUserId, CancellationToken cancellationToken) =>
        AcquireWriteLockAsync("SoloMate.TripPlanning.TravelerWrite:" + travelerUserId.ToString("N"), cancellationToken);

    private async Task AcquireWriteLockAsync(string lockResource, CancellationToken cancellationToken)
    {
        var current = _context.Database.CurrentTransaction
            ?? throw new InvalidOperationException("Trip write transaction is missing.");

        await using var command = _context.Database.GetDbConnection().CreateCommand();
        command.Transaction = current.GetDbTransaction();
        command.CommandTimeout = 30;
        command.CommandText = """
            DECLARE @lockResult int;
            EXEC @lockResult = sys.sp_getapplock
                @Resource = @resource,
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @LockTimeout = 15000,
                @DbPrincipal = N'public';
            SELECT @lockResult;
            """;

        var resource = command.CreateParameter();
        resource.ParameterName = "@resource";
        resource.DbType = DbType.String;
        resource.Value = lockResource;
        command.Parameters.Add(resource);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        if (result is null || result is DBNull || Convert.ToInt32(result) < 0)
        {
            throw new InvalidOperationException("Trip Planning write lock unavailable.");
        }
    }
    private void AddItineraryChildren(
        Guid tripId,
        TripWritePlan plan,
        IReadOnlyList<TripWriteDaySchedule> schedule,
        DateTimeOffset now)
    {
        var scheduleByDay =
            schedule.ToDictionary(s => s.DayNumber);

        foreach (var dayPlan in plan.Days
            .OrderBy(d => d.DayNumber))
        {
            var daySchedule =
                scheduleByDay[dayPlan.DayNumber];

            var day = new ItineraryDay
            {
                DayId = Guid.NewGuid(),

                TripId = tripId,

                DayNumber = dayPlan.DayNumber,

                LocalDate = dayPlan.LocalDate,

                PlannedStartLocal =
                    daySchedule.PlannedStartLocal,

                Notes = null,

                IsActive = true
            };

            _context.ItineraryDays.Add(day);

            var scheduleByAttraction =
                daySchedule.Stops.ToDictionary(
                    s => s.AttractionId);

            foreach (var stopPlan in dayPlan.Stops
                .OrderBy(s => s.SortOrder))
            {
                var stopSchedule =
                    scheduleByAttraction[
                        stopPlan.AttractionId];

                var stop = new TripStop
                {
                    TripStopId = Guid.NewGuid(),

                    TripId = tripId,

                    DayId = day.DayId,

                    AttractionId =
                        stopPlan.AttractionId,

                    SortOrder =
                        stopPlan.SortOrder,

                    VisitMinutes =
                        stopPlan.VisitMinutes,

                    Notes = stopPlan.Notes,

                    PlannedArrivalUtc =
                        stopSchedule.PlannedArrivalUtc?
                            .ToUniversalTime(),

                    PlannedDepartureUtc =
                        stopSchedule.PlannedDepartureUtc?
                            .ToUniversalTime(),

                    StopStatus =
                        _policy.InitialStopStatus
                };

                _context.TripStops.Add(stop);
            }
        }

        foreach (var interestId in plan.InterestIds)
        {
            var selection = new ActivitySelection
            {
                SelectionId = Guid.NewGuid(),

                TripId = tripId,

                InterestId = interestId,

                CreatedAtUtc = now
            };

            _context.ActivitySelections.Add(selection);
        }
    }

    private async Task RegisterGoogleReferencesAsync(TripWritePlan plan, CancellationToken cancellationToken)
    {
        var references = plan.Days.SelectMany(d => d.Stops).Where(s => s.GooglePlaceId is not null).OrderBy(s => s.AttractionId).ToArray();
        foreach (var stop in references)
        {
            var placeId = stop.GooglePlaceId!;
            if (!GoogleDraftReference.IsValidPlaceId(placeId) || GoogleDraftReference.Create(plan.DistrictId, placeId) != stop.AttractionId)
                throw new ValidationException("Invalid Google place reference.");
            await AcquireWriteLockAsync("SoloMate.TripPlanning.GoogleReference:" + stop.AttractionId.ToString("N"), cancellationToken);
            var existing = await _context.Attractions.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(a => a.AttractionId == stop.AttractionId, cancellationToken);
            if (existing is not null)
            {
                if (!existing.IsActive || existing.DistrictId != plan.DistrictId || !string.Equals(existing.GooglePlaceId, placeId, StringComparison.Ordinal))
                    throw new ValidationException("Google reference conflicts with an existing place.");
                continue;
            }
            // A reference-only identity, never an imported catalogue attraction.
            _context.Attractions.Add(new Attraction { AttractionId = stop.AttractionId, DistrictId = plan.DistrictId, GooglePlaceId = placeId, Name = "Google Maps place reference", Latitude = null, Longitude = null, IsActive = true });
        }
    }

    private async Task ValidateCatalogueAsync(
        TripWritePlan plan,
        CancellationToken cancellationToken)
    {
        bool districtExists =
            await _context.Districts
                .AsNoTracking()
                .AnyAsync(d =>
                    d.DistrictId == plan.DistrictId &&
                    d.IsActive,
                    cancellationToken);

        if (!districtExists)
        {
            throw new ValidationException(
                "The selected district is unavailable.");
        }

        var attractionIds = plan.Days
            .SelectMany(d => d.Stops)
            .Where(s => s.GooglePlaceId is null)
            .Select(s => s.AttractionId)
            .Distinct()
            .ToArray();

        int validAttractions = attractionIds.Length == 0 ? 0 :
            await _context.Attractions.IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(a =>
                    attractionIds.Contains(
                        a.AttractionId) &&
                    a.IsActive &&
                    _context.Districts.Any(d =>
                        d.DistrictId == a.DistrictId &&
                        d.IsActive),
                    cancellationToken);

        if (validAttractions != attractionIds.Length)
        {
            throw new ValidationException(
                "One or more attractions are unavailable.");
        }

        var interestIds = plan.InterestIds
            .Distinct()
            .ToArray();

        if (interestIds.Length > 0)
        {
            int validInterests =
                await _context.Interests
                    .AsNoTracking()
                    .CountAsync(i =>
                        interestIds.Contains(i.InterestId) &&
                        i.IsActive,
                        cancellationToken);

            if (validInterests != interestIds.Length)
            {
                throw new ValidationException(
                    "One or more interests are unavailable.");
            }
        }
    }

    private string ValidatePlan(
        TripWritePlan plan,
        IReadOnlyList<TripWriteDaySchedule> schedule)
    {
        if (string.IsNullOrWhiteSpace(plan.Title) ||
            plan.Title.Length > 140)
        {
            throw new ValidationException(
                "Invalid trip title.");
        }

        if (plan.DistrictId == Guid.Empty)
        {
            throw new ValidationException(
                "Invalid district identifier.");
        }

        if (plan.EndDate < plan.StartDate)
        {
            throw new ValidationException(
                "Invalid trip date range.");
        }

        TripPlanningApprovedPolicies.ValidateDuration(plan.StartDate, plan.EndDate);

        string? travelMode =
            _policy.AllowedTravelModes.FirstOrDefault(
                mode => string.Equals(
                    mode,
                    plan.TravelMode.Trim(),
                    StringComparison.OrdinalIgnoreCase));

        if (travelMode is null)
        {
            throw new ValidationException(
                "The selected travel mode is not approved.");
        }

        ValidateLocation(plan.StartPoint);
        ValidateLocation(plan.Destination);

        if (plan.Days.Count == 0 ||
            schedule.Count != plan.Days.Count)
        {
            throw new ValidationException(
                "A complete itinerary is required.");
        }

        int totalDays =
            plan.EndDate.DayNumber -
            plan.StartDate.DayNumber + 1;

        var scheduleByDay =
            new Dictionary<int, TripWriteDaySchedule>();

        foreach (var scheduledDay in schedule)
        {
            if (!scheduleByDay.TryAdd(
                scheduledDay.DayNumber,
                scheduledDay))
            {
                throw new ValidationException(
                    "Duplicate scheduled day.");
            }
        }

        var dayNumbers = new HashSet<int>();

        var attractionIds = new HashSet<Guid>();

        foreach (var day in plan.Days)
        {
            if (day.DayNumber < 1 ||
                day.DayNumber > totalDays ||
                !dayNumbers.Add(day.DayNumber))
            {
                throw new ValidationException(
                    "Invalid or duplicate itinerary day.");
            }

            if (day.LocalDate !=
                plan.StartDate.AddDays(day.DayNumber - 1))
            {
                throw new ValidationException(
                    "Invalid itinerary date.");
            }

            if (!scheduleByDay.TryGetValue(
                    day.DayNumber,
                    out var daySchedule) ||
                day.Stops.Count == 0 ||
                daySchedule.Stops.Count != day.Stops.Count)
            {
                throw new ValidationException(
                    "The itinerary schedule is incomplete.");
            }

            var scheduledStops =
                new Dictionary<Guid, TripWriteStopSchedule>();

            foreach (var item in daySchedule.Stops)
            {
                if (!scheduledStops.TryAdd(
                    item.AttractionId,
                    item))
                {
                    throw new ValidationException(
                        "Duplicate scheduled attraction.");
                }
            }

            var positions = new HashSet<int>();

            DateTimeOffset? previousDeparture = null;

            foreach (var stop in day.Stops
                .OrderBy(s => s.SortOrder))
            {
                if (stop.AttractionId == Guid.Empty ||
                    !attractionIds.Add(stop.AttractionId))
                {
                    throw new ValidationException(
                        "Invalid or duplicate attraction.");
                }

                if (stop.SortOrder < 1 ||
                    !positions.Add(stop.SortOrder))
                {
                    throw new ValidationException(
                        "Invalid or duplicate stop order.");
                }

                if (stop.VisitMinutes <= 0)
                {
                    throw new ValidationException(
                        "Visit duration must be positive.");
                }

                if (stop.Notes?.Length > 500)
                {
                    throw new ValidationException(
                        "Stop notes cannot exceed 500 characters.");
                }

                if (!scheduledStops.TryGetValue(
                    stop.AttractionId,
                    out var stopSchedule))
                {
                    throw new ValidationException(
                        "A stop schedule is missing.");
                }

                if (stopSchedule.PlannedArrivalUtc
                        is not DateTimeOffset arrival ||
                    stopSchedule.PlannedDepartureUtc
                        is not DateTimeOffset departure)
                {
                    throw new ValidationException(
                        "Arrival and departure times are required.");
                }

                if (departure < arrival ||
                    (departure - arrival).TotalMinutes
                        < stop.VisitMinutes)
                {
                    throw new ValidationException(
                        "Invalid scheduled visit duration.");
                }

                if (previousDeparture.HasValue &&
                    arrival < previousDeparture.Value)
                {
                    throw new ValidationException(
                        "Scheduled attractions overlap.");
                }

                var localArrival = arrival.ToOffset(
                    TimeSpan.FromMinutes(330));

                var localDeparture = departure.ToOffset(
                    TimeSpan.FromMinutes(330));

                if (DateOnly.FromDateTime(
                        localArrival.DateTime) != day.LocalDate ||
                    DateOnly.FromDateTime(
                        localDeparture.DateTime) != day.LocalDate ||
                    TimeOnly.FromDateTime(
                        localArrival.DateTime) <
                            daySchedule.PlannedStartLocal)
                {
                    throw new ValidationException(
                        "A stop is outside its scheduled day.");
                }

                previousDeparture = departure;
            }
        }

        if (plan.InterestIds.Any(
                id => id == Guid.Empty) ||
            plan.InterestIds.Distinct().Count() !=
                plan.InterestIds.Count)
        {
            throw new ValidationException(
                "Invalid or duplicate interest identifiers.");
        }

        return travelMode;
    }

    private void ValidateLocation(
        TripWriteLocation location)
    {
        if (location.Latitude < -90 ||
            location.Latitude > 90 ||
            location.Longitude < -180 ||
            location.Longitude > 180)
        {
            throw new ValidationException(
                "Invalid location coordinates.");
        }

        if (location.Source != "manual" &&
            location.Source != "gps")
        {
            throw new ValidationException(
                "Invalid location source.");
        }

        if (location.Source == "gps" &&
            !_policy.AllowGpsStorage)
        {
            throw new ValidationException(
                "Private GPS storage is not enabled.");
        }
    }

    private void ValidatePolicy()
    {
        string[] databaseStatuses =
        {
            "Draft",
            "Saved",
            "InProgress",
            "Completed",
            "Cancelled"
        };

        if (_policy.InitialTripStatus != "Draft" &&
            _policy.InitialTripStatus != "Saved")
        {
            throw new InvalidOperationException(
                "Invalid initial trip status configuration.");
        }

        if (string.IsNullOrWhiteSpace(
                _policy.InitialStopStatus) ||
            _policy.InitialStopStatus.Length > 20)
        {
            throw new InvalidOperationException(
                "Invalid initial stop status configuration.");
        }

        if (_policy.AllowedTravelModes is null ||
            _policy.AllowedTravelModes.Count == 0 ||
            _policy.AllowedTravelModes.Any(mode =>
                string.IsNullOrWhiteSpace(mode) ||
                mode.Length > 20))
        {
            throw new InvalidOperationException(
                "Invalid travel mode configuration.");
        }

        if (_policy.EditableStatuses is null ||
            _policy.EditableStatuses.Any(status =>
                !databaseStatuses.Contains(
                    status,
                    StringComparer.Ordinal)))
        {
            throw new InvalidOperationException(
                "Invalid editable status configuration.");
        }
    }
}
