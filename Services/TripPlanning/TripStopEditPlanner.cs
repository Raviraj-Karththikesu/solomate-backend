using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Solo_Mate_backend.DTOs.TripPlanning;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed class TripStopEditConflictException
    : Exception
{
    public TripStopEditConflictException(string message)
        : base(message)
    {
    }
}

public sealed class TripStopEditPlanner
{
    private sealed record EditableStop(
        Guid? TripStopId,
        Guid AttractionId,
        int VisitMinutes,
        string? Notes);

    // ADD ATTRACTION

    public UpdateTripRequest AddStop(
        TripDetailsDto trip,
        AddTripStopRequest request)
    {
        ValidateRequest(trip, request);

        Guid attractionId =
            request.AttractionId.GetValueOrDefault();

        int dayNumber =
            request.DayNumber.GetValueOrDefault();

        int position =
            request.Position.GetValueOrDefault();

        int visitMinutes =
            request.VisitMinutes.GetValueOrDefault();

        if (attractionId == Guid.Empty)
        {
            throw new ValidationException(
                "AttractionId must not be empty.");
        }

        ValidateDayNumber(trip, dayNumber);

        var days = ReadExistingStops(trip);

        // Do not allow the same attraction twice.

        bool alreadyExists =
            days.Values
                .SelectMany(stops => stops)
                .Any(stop =>
                    stop.AttractionId == attractionId);

        if (alreadyExists)
        {
            throw new ValidationException(
                "The attraction already exists in this trip.");
        }

        if (!days.TryGetValue(
                dayNumber,
                out var dayStops))
        {
            dayStops = new List<EditableStop>();

            days.Add(dayNumber, dayStops);
        }

        if (position < 1 ||
            position > dayStops.Count + 1)
        {
            throw new ValidationException(
                "Invalid attraction position.");
        }

        var newStop = new EditableStop(
            TripStopId: null,
            AttractionId: attractionId,
            VisitMinutes: visitMinutes,
            Notes: request.Notes);

        dayStops.Insert(
            position - 1,
            newStop);

        return BuildUpdateRequest(
            trip,
            days,
            request.RowVersion!);
    }

    // REMOVE ATTRACTION

    public UpdateTripRequest RemoveStop(
        TripDetailsDto trip,
        RemoveTripStopRequest request)
    {
        ValidateRequest(trip, request);

        Guid stopId =
            request.TripStopId.GetValueOrDefault();

        if (stopId == Guid.Empty)
        {
            throw new ValidationException(
                "TripStopId must not be empty.");
        }

        var days = ReadExistingStops(trip);

        bool removed = false;

        foreach (var dayStops in days.Values)
        {
            int index = dayStops.FindIndex(
                stop => stop.TripStopId == stopId);

            if (index < 0)
            {
                continue;
            }

            dayStops.RemoveAt(index);

            removed = true;

            break;
        }

        if (!removed)
        {
            throw new ValidationException(
                "The selected stop does not exist in this trip.");
        }

        // Existing Save/Update contract requires
        // at least one attraction.

        int remainingStops =
            days.Values.Sum(stops => stops.Count);

        if (remainingStops == 0)
        {
            throw new ValidationException(
                "A trip must contain at least one attraction.");
        }

        return BuildUpdateRequest(
            trip,
            days,
            request.RowVersion!);
    }

    // REORDER ATTRACTIONS

    public UpdateTripRequest ReorderStops(
        TripDetailsDto trip,
        ReorderTripStopsRequest request)
    {
        ValidateRequest(trip, request);

        int dayNumber =
            request.DayNumber.GetValueOrDefault();

        ValidateDayNumber(trip, dayNumber);

        var days = ReadExistingStops(trip);

        if (!days.TryGetValue(
                dayNumber,
                out var existingStops) ||
            existingStops.Count == 0)
        {
            throw new ValidationException(
                "The selected itinerary day has no attractions.");
        }

        var requestedIds =
            request.OrderedTripStopIds!;

        if (requestedIds.Length != existingStops.Count)
        {
            throw new ValidationException(
                "The requested order must include every " +
                "stop in the selected day.");
        }

        if (requestedIds.Any(id => id == Guid.Empty))
        {
            throw new ValidationException(
                "Stop identifiers must not be empty.");
        }

        if (requestedIds.Distinct().Count() !=
            requestedIds.Length)
        {
            throw new ValidationException(
                "Duplicate stop identifiers are not allowed.");
        }

        var existingById =
            existingStops.ToDictionary(
                stop => stop.TripStopId.GetValueOrDefault());

        var reorderedStops =
            new List<EditableStop>();

        foreach (var stopId in requestedIds)
        {
            if (!existingById.TryGetValue(
                    stopId,
                    out var stop))
            {
                throw new ValidationException(
                    "A stop does not belong to the " +
                    "selected itinerary day.");
            }

            reorderedStops.Add(stop);
        }

        days[dayNumber] = reorderedStops;

        return BuildUpdateRequest(
            trip,
            days,
            request.RowVersion!);
    }

    // READ THE EXISTING ITINERARY

    private static SortedDictionary<
        int, List<EditableStop>>
        ReadExistingStops(TripDetailsDto trip)
    {
        var days = new SortedDictionary<
            int, List<EditableStop>>();

        var existingIds = new HashSet<Guid>();

        foreach (var day in trip.Days
            .OrderBy(d => d.DayNumber))
        {
            ValidateDayNumber(
                trip,
                day.DayNumber);

            var stops = new List<EditableStop>();

            foreach (var stop in day.Stops
                .OrderBy(s => s.SortOrder))
            {
                if (stop.TripStopId == Guid.Empty ||
                    !existingIds.Add(stop.TripStopId))
                {
                    throw new InvalidOperationException(
                        "Invalid existing itinerary stop identity.");
                }

                stops.Add(new EditableStop(
                    stop.TripStopId,
                    stop.AttractionId,
                    stop.VisitMinutes,
                    stop.Notes));
            }

            if (!days.TryAdd(day.DayNumber, stops))
            {
                throw new InvalidOperationException(
                    "Duplicate existing itinerary day.");
            }
        }

        return days;
    }

    // PREPARE THE UPDATED REQUEST

    private static UpdateTripRequest BuildUpdateRequest(
        TripDetailsDto trip,
        SortedDictionary<int, List<EditableStop>> days,
        byte[] expectedVersion)
    {
        var updatedStops =
            new List<TripSaveStopDto>();

        foreach (var day in days)
        {
            for (int index = 0;
                 index < day.Value.Count;
                 index++)
            {
                var stop = day.Value[index];

                updatedStops.Add(
                    new TripSaveStopDto
                    {
                        AttractionId = stop.AttractionId,

                        DayNumber = day.Key,

                        SortOrder = index + 1,

                        VisitMinutes = stop.VisitMinutes,

                        Notes = stop.Notes
                    });
            }
        }

        if (updatedStops.Count == 0)
        {
            throw new ValidationException(
                "At least one attraction is required.");
        }

        var result = new UpdateTripRequest
        {
            Title = trip.Title,

            DistrictId = trip.DistrictId,

            StartPoint = MapLocation(trip.StartPoint),

            Destination = MapLocation(trip.Destination),

            StartDate = trip.StartDate,

            EndDate = trip.EndDate,

            TravelMode = trip.TravelMode,

            InterestIds = trip.InterestIds.ToArray(),

            Stops = updatedStops.ToArray(),

            RowVersion = expectedVersion.ToArray()
        };

        Validator.ValidateObject(
            result,
            new ValidationContext(result),
            validateAllProperties: true);

        return result;
    }

    // LOCATION MAPPING

    private static LocationInputDto MapLocation(
        LocationDetailsDto? location)
    {
        if (location is null ||
            !location.Latitude.HasValue ||
            !location.Longitude.HasValue)
        {
            throw new ValidationException(
                "The trip has incomplete location information.");
        }

        return new LocationInputDto
        {
            Latitude = location.Latitude,

            Longitude = location.Longitude,

            Source = location.Source
        };
    }

    // VALIDATE THE DAY ASSIGNMENT

    private static void ValidateDayNumber(
        TripDetailsDto trip,
        int dayNumber)
    {
        int totalDays =
            trip.EndDate.DayNumber -
            trip.StartDate.DayNumber + 1;

        if (dayNumber < 1 ||
            dayNumber > totalDays)
        {
            throw new ValidationException(
                "The selected day is outside the trip dates.");
        }
    }

    // VALIDATE INPUT AND CONCURRENCY TOKEN

    private static void ValidateRequest(
        TripDetailsDto trip,
        TripStopEditRequest request)
    {
        ArgumentNullException.ThrowIfNull(trip);

        ArgumentNullException.ThrowIfNull(request);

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

        if (!trip.RowVersion.SequenceEqual(
                request.RowVersion))
        {
            throw new TripStopEditConflictException(
                "The trip has changed. Reload the itinerary " +
                "before editing attractions.");
        }
    }
}
