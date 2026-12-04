using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed class RoutePlanningService
    : IRoutePlanningService
{
    private readonly IAttractionRepository
        _attractionRepository;

    private readonly IPublicRouteLocationRepository
        _locationRepository;

    private readonly IRoutingService
        _routingService;

    private readonly IPlaceDetailsProvider? _places;

    public RoutePlanningService(
        IAttractionRepository attractionRepository,
        IPublicRouteLocationRepository locationRepository,
        IRoutingService routingService,
        IPlaceDetailsProvider? places = null)
    {
        _attractionRepository = attractionRepository;
        _locationRepository = locationRepository;
        _routingService = routingService;
        _places = places;
    }

    public async Task<RouteEstimateResponse>
        GeneratePreviewAsync(
            RouteEstimateRequest request,
            SchedulingOptions options,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);

        cancellationToken.ThrowIfCancellationRequested();

        ValidateRequest(request, options);

        DateOnly startDate = request.StartDate!.Value;
        DateOnly endDate = request.EndDate!.Value;

        string travelMode =
            request.TravelMode!.Trim().ToUpperInvariant();

        // Resolve approved public catalogue locations.

        var origin = await ResolvePublicLocationAsync(
            request.Origin!,
            cancellationToken);

        var destination = await ResolvePublicLocationAsync(
            request.Destination!,
            cancellationToken);

        var waypoints = new List<PublicRouteWaypoint>();

        var attractions = new List<AttractionDto>();

        // Resolve attraction coordinates from the repository.

        foreach (var selection in request.Stops!)
        {
            cancellationToken.ThrowIfCancellationRequested();

            AttractionDto? attraction;
            if (!string.IsNullOrWhiteSpace(selection!.GooglePlaceId))
            {
                var placeId = selection.GooglePlaceId!;
                if (_places is null || _routingService is not GoogleRoutesService)
                    throw new ValidationException("Live Google places require Google Places and Google Routes.");
                if (!GoogleDraftReference.IsValidPlaceId(placeId) ||
                    selection.AttractionId != GoogleDraftReference.Create(request.DistrictId!.Value, placeId))
                    throw new ValidationException("Invalid Google draft reference. Search for the place again.");
                // Re-resolve provider coordinates on the server. Never trust the
                // client coordinates or write Google content to the catalogue.
                var place = await _places.GetPlaceAsync(placeId, cancellationToken);
                if (place.Status != "Available" || place.PlaceId != placeId ||
                    string.IsNullOrWhiteSpace(place.DisplayName) ||
                    !place.Latitude.HasValue || !place.Longitude.HasValue)
                    throw new ValidationException("A live Google place could not be resolved. Search for it again.");
                attraction = new AttractionDto
                {
                    AttractionId = selection.AttractionId!.Value,
                    DistrictId = request.DistrictId.Value,
                    Name = place.DisplayName!,
                    Latitude = place.Latitude,
                    Longitude = place.Longitude
                };
            }
            else
            {
                attraction = await _attractionRepository.GetByIdAsync(
                    selection.AttractionId!.Value, cancellationToken);
            }

            if (attraction?.GooglePlaceId is not null && _routingService is not GoogleRoutesService)
                throw new ValidationException("Google places require Google road routing.");

            if (attraction is null ||
                attraction.AttractionId !=
                    selection.AttractionId.Value)
            {
                throw new ValidationException(
                    "A selected attraction is unavailable.");
            }

            if (!attraction.Latitude.HasValue ||
                !attraction.Longitude.HasValue)
            {
                throw new ValidationException(
                    "A selected attraction has no valid location.");
            }

            if (!DistanceCalculator.IsValidCoordinates(
                attraction.Latitude.Value,
                attraction.Longitude.Value))
            {
                throw new ValidationException(
                    "Invalid attraction coordinates.");
            }

            attractions.Add(attraction);

            waypoints.Add(new PublicRouteWaypoint(
                attraction.Latitude.Value,
                attraction.Longitude.Value,
                attraction.AttractionId));
        }

        // Calculate road route using the active provider.

        var route = await _routingService.ComputeAsync(
            origin,
            destination,
            waypoints,
            travelMode,
            cancellationToken);

        var warnings = new List<string>(
            route.Warnings);

        // Do not calculate schedules using unavailable legs.

        if (route.RouteStatus != "Available")
        {
            warnings.Add(
                "Itinerary was not generated because " +
                "the complete road route is unavailable.");

            return BuildResponse(
                route,
                route.RouteStatus == "Partial"
                    ? "Partial"
                    : "Unavailable",
                "NotGenerated",
                warnings);
        }

        if (!HasValidLegs(route, waypoints))
        {
            warnings.Add(
                "The routing provider returned invalid " +
                "or incomplete route legs.");

            return BuildResponse(
                route,
                "Unavailable",
                "NotGenerated",
                warnings);
        }

        // Convert provider route durations into scheduler inputs.

        var schedulingStops =
            new List<SchedulingStop>();

        for (int index = 0;
             index < attractions.Count;
             index++)
        {
            var attraction = attractions[index];

            var selection = request.Stops![index]!;

            var leg = route.LegResults[index];

            schedulingStops.Add(
                new SchedulingStop(
                    attraction.AttractionId,
                    attraction.Name,
                    selection.VisitMinutes!.Value,
                    leg.DurationSeconds,
                    VerifiedHours: null));
        }

        // The final leg connects the last attraction
        // to the selected destination.

        long? finalTravelSeconds =
            route.LegResults[^1].DurationSeconds;

        // Generate the itinerary without AI.

        var schedule = ItineraryScheduler.Generate(
            startDate,
            endDate,
            schedulingStops,
            finalTravelSeconds,
            options);

        warnings.AddRange(schedule.Warnings);

        if (!schedule.IsComplete)
        {
            return BuildResponse(
                route,
                "Available",
                "Conflict",
                warnings);
        }

        return BuildResponse(
            route,
            "Available",
            "Complete",
            warnings,
            schedule);
    }

    private async Task<PublicRouteWaypoint>
        ResolvePublicLocationAsync(
            LocationInputDto location,
            CancellationToken cancellationToken)
    {
        Validator.ValidateObject(
            location,
            new ValidationContext(location),
            validateAllProperties: true);

        // GPS routing is disabled until privacy approval.

        if (location.Source != "manual")
        {
            throw new ValidationException(
                "Routing currently supports approved " +
                "public locations only.");
        }

        if (!location.Latitude.HasValue ||
            !location.Longitude.HasValue ||
            !DistanceCalculator.IsValidCoordinates(
                location.Latitude.Value,
                location.Longitude.Value))
        {
            throw new ValidationException(
                "Invalid location coordinates.");
        }

        // Match SQL Server decimal(9,6) precision.

        decimal latitude = decimal.Round(
            (decimal)location.Latitude.Value,
            6,
            MidpointRounding.AwayFromZero);

        decimal longitude = decimal.Round(
            (decimal)location.Longitude.Value,
            6,
            MidpointRounding.AwayFromZero);

        var waypoint =
            await _locationRepository.FindPublicWaypointAsync(
                latitude,
                longitude,
                cancellationToken);

        if (waypoint is null ||
            !DistanceCalculator.IsValidCoordinates(
                waypoint.Latitude,
                waypoint.Longitude))
        {
            throw new ValidationException(
                "Select an approved public catalogue location.");
        }

        // Send only coordinates obtained from the catalogue.

        return new PublicRouteWaypoint(
            waypoint.Latitude,
            waypoint.Longitude);
    }

    private static void ValidateRequest(
        RouteEstimateRequest request,
        SchedulingOptions options)
    {
        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        if (!request.StartDate.HasValue ||
            !request.EndDate.HasValue)
        {
            throw new ValidationException(
                "Trip dates are required.");
        }

        int tripDays =
            request.EndDate.Value.DayNumber -
            request.StartDate.Value.DayNumber + 1;

        if (tripDays < 1 ||
            options.MaxTripDays <= 0 ||
            tripDays > options.MaxTripDays)
        {
            throw new ValidationException(
                "Invalid trip date range.");
        }

        if (options.DailyEnd <= options.DailyStart ||
            options.BreakAfterActivityMinutes < 0 ||
            options.BreakMinutes < 0 ||
            ((options.BreakAfterActivityMinutes == 0) !=
             (options.BreakMinutes == 0)))
        {
            throw new ValidationException(
                "Invalid scheduling configuration.");
        }

        if (request.TravelMode?
            .Trim().ToUpperInvariant() != "DRIVE")
        {
            throw new ValidationException(
                "Only DRIVE mode is currently enabled.");
        }

        if (request.Stops is null ||
            request.Stops.Length == 0)
        {
            throw new ValidationException(
                "At least one attraction is required.");
        }

        if (request.Stops.Length > 48)
        {
            throw new ValidationException(
                "A maximum of 48 attraction stops " +
                "is supported.");
        }

        if (!request.PreserveManualOrder)
        {
            throw new ValidationException(
                "Automatic route optimization " +
                "is not enabled.");
        }

        var attractionIds = new HashSet<Guid>();

        foreach (var stop in request.Stops)
        {
            if (stop is null)
            {
                throw new ValidationException(
                    "An attraction selection is missing.");
            }

            Validator.ValidateObject(
                stop,
                new ValidationContext(stop),
                validateAllProperties: true);

            if (!attractionIds.Add(
                stop.AttractionId!.Value))
            {
                throw new ValidationException(
                    "Duplicate attractions are not allowed.");
            }
        }

        // Do not silently ignore explicit start times.

        if (request.TravelStartAtUtc.HasValue)
        {
            var localStart =
                request.TravelStartAtUtc.Value.ToOffset(
                    TimeSpan.FromMinutes(330));

            if (DateOnly.FromDateTime(localStart.DateTime)
                    != request.StartDate.Value ||
                TimeOnly.FromDateTime(localStart.DateTime)
                    != options.DailyStart)
            {
                throw new ValidationException(
                    "Travel start time must match the " +
                    "configured first-day start time.");
            }
        }
    }

    private static bool HasValidLegs(
        RouteEstimateResponse route,
        IReadOnlyList<PublicRouteWaypoint> waypoints)
    {
        if (route.LegResults.Count != waypoints.Count + 1)
        {
            return false;
        }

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
                !leg.DistanceMeters.HasValue ||
                !leg.DurationSeconds.HasValue ||
                leg.DistanceMeters.Value < 0 ||
                leg.DurationSeconds.Value < 0 ||
                leg.DistanceMeters.Value > int.MaxValue ||
                leg.DurationSeconds.Value > int.MaxValue)
            {
                return false;
            }
        }

        return true;
    }

    private static RouteEstimateResponse BuildResponse(
        RouteEstimateResponse route,
        string routeStatus,
        string itineraryStatus,
        IEnumerable<string> warnings,
        ItineraryScheduleResult? schedule = null)
    {
        bool completeRoute =
            routeStatus == "Available";

        return new RouteEstimateResponse
        {
            RouteStatus = routeStatus,

            ItineraryStatus = itineraryStatus,

            TravelMode = route.TravelMode,

            Source = route.Source,

            DistanceMeters = completeRoute
                ? route.LegResults.Sum(
                    x => x.DistanceMeters!.Value)
                : null,

            DurationSeconds = completeRoute
                ? route.LegResults.Sum(
                    x => x.DurationSeconds!.Value)
                : null,

            EncodedPolyline = completeRoute
                ? route.EncodedPolyline
                : null,

            LegResults = route.LegResults,

            ProposedDays = schedule?.Days
                ?? Array.Empty<ProposedItineraryDayDto>(),

            DestinationArrivalUtc =
                schedule?.DestinationArrivalUtc,

            Warnings = warnings
                .Distinct()
                .ToArray(),

            CalculatedAtUtc = route.CalculatedAtUtc
        };
    }
}
