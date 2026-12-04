using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Services.TripPlanning.GoogleMaps;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed class TripScheduleUnavailableException
    : Exception
{
    public TripScheduleUnavailableException(string message)
        : base(message)
    {
    }
}

public sealed class TripScheduleConflictException
    : Exception
{
    public TripScheduleConflictException(string message)
        : base(message)
    {
    }
}

public sealed class TripWriteSchedulingService
{
    private readonly IAttractionRepository
        _attractionRepository;

    private readonly IPublicRouteLocationRepository
        _locationRepository;

    private readonly IRoutingService _routingService;

    private readonly SchedulingOptions _options;

    private readonly TripWritePolicy _policy;
    private readonly IPlaceDetailsProvider? _places;

    public TripWriteSchedulingService(
        IAttractionRepository attractionRepository,
        IPublicRouteLocationRepository locationRepository,
        IRoutingService routingService,
        SchedulingOptions options,
        TripWritePolicy policy, IPlaceDetailsProvider? places = null)
    {
        _attractionRepository = attractionRepository;
        _locationRepository = locationRepository;
        _routingService = routingService;
        _options = options;
        _policy = policy;
        _places = places;
    }

    // Retain the existing schedule-only contract for existing callers.
    public async Task<IReadOnlyList<TripWriteDaySchedule>> BuildAsync(
        TripWritePlan plan,
        CancellationToken cancellationToken = default)
    {
        var result = await BuildWithWarningsAsync(plan, cancellationToken);
        return result.Days;
    }

    public async Task<(IReadOnlyList<TripWriteDaySchedule> Days,
        IReadOnlyList<string> Warnings)> BuildWithWarningsAsync(
        TripWritePlan plan,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        cancellationToken.ThrowIfCancellationRequested();

        ValidateSchedulingInputs(plan);

        // Resolve public catalogue origin and destination.

        var origin = await ResolvePublicLocationAsync(
            plan.StartPoint,
            cancellationToken);

        var destination = await ResolvePublicLocationAsync(
            plan.Destination,
            cancellationToken);

        // Preserve manually selected days and stop order.

        var orderedDays = plan.Days
            .OrderBy(d => d.DayNumber)
            .ToArray();

        var waypoints =
            new List<PublicRouteWaypoint>();

        var attractionNames =
            new Dictionary<Guid, string>();

        foreach (var day in orderedDays)
        {
            foreach (var stop in day.Stops
                .OrderBy(s => s.SortOrder))
            {
                cancellationToken
                    .ThrowIfCancellationRequested();

                var attraction = stop.GooglePlaceId is string googleId
                    ? await GoogleTripPlaceResolver.ResolveAsync(_places, plan.DistrictId, stop.AttractionId, googleId, cancellationToken)
                    : await _attractionRepository.GetByIdAsync(stop.AttractionId, cancellationToken);
                if ((stop.GooglePlaceId is not null || attraction?.GooglePlaceId is not null) &&
                    _routingService is not GoogleRoutesService)
                    throw new ValidationException("Google places require Google road routing.");

                if (attraction is null ||
                    attraction.AttractionId !=
                        stop.AttractionId ||
                    !attraction.Latitude.HasValue ||
                    !attraction.Longitude.HasValue)
                {
                    throw new ValidationException(
                        "A selected attraction is unavailable.");
                }

                if (!DistanceCalculator
                    .IsValidCoordinates(
                        attraction.Latitude.Value,
                        attraction.Longitude.Value))
                {
                    throw new ValidationException(
                        "A selected attraction has invalid coordinates.");
                }

                waypoints.Add(
                    new PublicRouteWaypoint(
                        attraction.Latitude.Value,
                        attraction.Longitude.Value,
                        attraction.AttractionId));

                if (!attractionNames.TryAdd(
                        attraction.AttractionId,
                        attraction.Name))
                {
                    throw new ValidationException(
                        "Duplicate attractions are not allowed.");
                }
            }
        }

        // Request the full road route once.

        var route = await _routingService.ComputeAsync(
            origin,
            destination,
            waypoints,
            plan.TravelMode.Trim().ToUpperInvariant(),
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        if (route.RouteStatus != "Available" ||
            route.LegResults.Count != waypoints.Count + 1)
        {
            throw new TripScheduleUnavailableException(
                "A complete road route is unavailable.");
        }

        // Validate route leg identity and duration.

        for (int index = 0;
             index < route.LegResults.Count;
             index++)
        {
            var leg = route.LegResults[index];

            Guid? expectedFrom = index == 0
                ? null
                : waypoints[index - 1].AttractionId;

            Guid? expectedTo = index == waypoints.Count
                ? null
                : waypoints[index].AttractionId;

            if (leg.LegNumber != index + 1 ||
                leg.Status != "Available" ||
                leg.FromAttractionId != expectedFrom ||
                leg.ToAttractionId != expectedTo ||
                !leg.DurationSeconds.HasValue ||
                !leg.DistanceMeters.HasValue ||
                leg.DurationSeconds.Value < 0 ||
                leg.DurationSeconds.Value > int.MaxValue ||
                leg.DistanceMeters.Value < 0 ||
                leg.DistanceMeters.Value > int.MaxValue)
            {
                throw new TripScheduleUnavailableException(
                    "The routing provider returned invalid route legs.");
            }
        }

        var results =
            new List<TripWriteDaySchedule>();

        var warnings = new List<string>();
        int routeLegIndex = 0;

        // Generate each manually assigned day separately.

        for (int dayIndex = 0;
             dayIndex < orderedDays.Length;
             dayIndex++)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            var day = orderedDays[dayIndex];

            bool isLastDay =
                dayIndex == orderedDays.Length - 1;

            var orderedStops = day.Stops
                .OrderBy(s => s.SortOrder)
                .ToArray();

            var schedulingStops =
                new List<SchedulingStop>();

            foreach (var stop in orderedStops)
            {
                var leg =
                    route.LegResults[routeLegIndex];

                schedulingStops.Add(
                    new SchedulingStop(
                        stop.AttractionId,
                        attractionNames[stop.AttractionId],
                        stop.VisitMinutes,
                        leg.DurationSeconds,
                        VerifiedHours: null));

                routeLegIndex++;
            }

            // Only the final itinerary day includes
            // travel to the selected destination.

            long finalTravelSeconds = isLastDay
                ? route.LegResults[^1]
                    .DurationSeconds!.Value
                : 0L;

            // Prevent automatic movement of stops
            // into another manually assigned day.

            var dailyOptions = _options with
            {
                MaxTripDays = 1,
                AllowOvernightAtPreviousStop = false
            };

            var schedule =
                ItineraryScheduler.Generate(
                    day.LocalDate,
                    day.LocalDate,
                    schedulingStops,
                    finalTravelSeconds,
                    dailyOptions);

            if (!schedule.IsComplete ||
                schedule.Days.Count != 1)
            {
                throw new TripScheduleConflictException(
                    $"The selected attractions cannot fit " +
                    $"within Day {day.DayNumber}. " +
                    "The assigned itinerary day remains unscheduled. " +
                    "Adjust the dates, stops or visit durations.");
            }

            // Do not discard reported availability limitations.
            warnings.AddRange(schedule.Warnings);
            var generatedDay = schedule.Days[0];

            if (!generatedDay.Stops
                .Select(s => s.AttractionId)
                .SequenceEqual(
                    orderedStops.Select(s => s.AttractionId)))
            {
                throw new TripScheduleConflictException(
                    "The generated itinerary does not match " +
                    "the selected attraction order.");
            }

            var generatedStops = generatedDay.Stops
                .Select(stop =>
                    new TripWriteStopSchedule(
                        stop.AttractionId,
                        stop.PlannedArrivalUtc,
                        stop.PlannedDepartureUtc))
                .ToArray();

            results.Add(
                new TripWriteDaySchedule(
                    day.DayNumber,
                    _options.DailyStart,
                    Array.AsReadOnly(generatedStops)));
        }

        return (results.AsReadOnly(), Array.AsReadOnly(warnings.Distinct(StringComparer.Ordinal).ToArray()));
    }

    private async Task<PublicRouteWaypoint>
        ResolvePublicLocationAsync(
            TripWriteLocation location,
            CancellationToken cancellationToken)
    {
        // Do not transmit private GPS coordinates.

        if (location.Source != "manual")
        {
            throw new ValidationException(
                "Routing currently requires public " +
                "catalogue locations.");
        }

        var waypoint =
            await _locationRepository
                .FindPublicWaypointAsync(
                    location.Latitude,
                    location.Longitude,
                    cancellationToken);

        if (waypoint is null ||
            !DistanceCalculator.IsValidCoordinates(
                waypoint.Latitude,
                waypoint.Longitude))
        {
            throw new ValidationException(
                "Select an available public catalogue location.");
        }

        return new PublicRouteWaypoint(
            waypoint.Latitude,
            waypoint.Longitude);
    }

    private void ValidateSchedulingInputs(
        TripWritePlan plan)
    {
        int totalDays =
            plan.EndDate.DayNumber -
            plan.StartDate.DayNumber + 1;

        if (totalDays < 1 ||
            _options.MaxTripDays <= 0 ||
            totalDays > _options.MaxTripDays)
        {
            throw new ValidationException(
                "The selected trip date range is invalid.");
        }

        if (_options.DailyEnd <= _options.DailyStart ||
            _options.BreakAfterActivityMinutes < 0 ||
            _options.BreakMinutes < 0 ||
            ((_options.BreakAfterActivityMinutes == 0) !=
             (_options.BreakMinutes == 0)))
        {
            throw new InvalidOperationException(
                "Invalid server scheduling configuration.");
        }

        if (!_policy.AllowedTravelModes.Any(mode =>
                string.Equals(
                    mode,
                    plan.TravelMode.Trim(),
                    StringComparison.OrdinalIgnoreCase)))
        {
            throw new ValidationException(
                "The selected travel mode is not approved.");
        }

        if (!string.Equals(
                plan.TravelMode.Trim(),
                "DRIVE",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException(
                "Only DRIVE routing is currently enabled.");
        }

        if (plan.Days.Count == 0)
        {
            throw new ValidationException(
                "At least one itinerary day is required.");
        }

        int totalStops =
            plan.Days.Sum(day => day.Stops.Count);

        if (totalStops < 1 || totalStops > 48)
        {
            throw new ValidationException(
                "A trip must contain between 1 and 48 attractions.");
        }

        // No approved persisted overnight-location contract exists yet.
        if (plan.Days.Count > 1)
        {
            throw new TripScheduleConflictException(
                "Multi-day routing is unavailable until the " +
                "approved overnight location contract is integrated.");
        }
    }
}
