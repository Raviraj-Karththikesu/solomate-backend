using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Solo_Mate_backend.DTOs.TripPlanning;

namespace Solo_Mate_backend.Services.TripPlanning;

public static class ItineraryScheduler
{
    private static readonly TimeSpan SriLankaOffset =
        TimeSpan.FromMinutes(330);

    public static ItineraryScheduleResult Generate(
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyList<SchedulingStop> stops,
        long? finalTravelSeconds,
        SchedulingOptions options)
    {
        ArgumentNullException.ThrowIfNull(stops);
        ArgumentNullException.ThrowIfNull(options);

        ValidateInputs(
            startDate,
            endDate,
            stops,
            options);

        if (!finalTravelSeconds.HasValue ||
            finalTravelSeconds.Value < 0)
        {
            return Failure(
                "Travel time to the destination is unavailable.");
        }

        if (stops.Any(x =>
            !x.TravelSecondsFromPrevious.HasValue ||
            x.TravelSecondsFromPrevious.Value < 0))
        {
            return Failure(
                "One or more route legs are unavailable.");
        }

        var days = new List<ProposedItineraryDayDto>();
        var warnings = new List<string>();

        var currentStops =
            new List<ProposedTripStopDto>();

        DateOnly currentDate = startDate;

        double dailyStartSeconds =
            options.DailyStart
                .ToTimeSpan().TotalSeconds;

        double dailyEndSeconds =
            options.DailyEnd
                .ToTimeSpan().TotalSeconds;

        double cursor = dailyStartSeconds;
        double activitySeconds = 0;

        long breakThresholdSeconds =
            options.BreakAfterActivityMinutes * 60L;

        long breakDurationSeconds =
            options.BreakMinutes * 60L;

        DateTimeOffset? destinationArrivalUtc = null;

        for (int index = 0;
             index < stops.Count;
             index++)
        {
            var stop = stops[index];

            long travelSeconds =
                stop.TravelSecondsFromPrevious!.Value;

            long visitSeconds =
                stop.VisitMinutes * 60L;

            bool isLastStop =
                index == stops.Count - 1;

            while (true)
            {
                var stopWarnings = new List<string>();

                double earliestArrival =
                    cursor + travelSeconds;

                double? arrival = FindArrivalTime(
                    stop,
                    currentDate,
                    earliestArrival,
                    visitSeconds,
                    stopWarnings);

                double nextActivitySeconds =
                    activitySeconds +
                    travelSeconds +
                    visitSeconds;

                bool applyBreak =
                    breakThresholdSeconds > 0 &&
                    nextActivitySeconds >=
                        breakThresholdSeconds &&
                    (!isLastStop ||
                     finalTravelSeconds.Value > 0);

                long scheduledBreak = applyBreak
                    ? breakDurationSeconds
                    : 0;

                double? departure = arrival.HasValue
                    ? arrival.Value +
                      visitSeconds
                    : null;

                double requiredEnd =
                    departure.HasValue
                        ? departure.Value +
                          scheduledBreak +
                          (isLastStop
                              ? finalTravelSeconds.Value
                              : 0)
                        : double.PositiveInfinity;

                if (departure.HasValue &&
                    requiredEnd <= dailyEndSeconds)
                {
                    currentStops.Add(
                        new ProposedTripStopDto
                        {
                            AttractionId =
                                stop.AttractionId,

                            AttractionName =
                                stop.AttractionName,

                            SortOrder =
                                currentStops.Count + 1,

                            VisitMinutes =
                                stop.VisitMinutes,

                            PlannedArrivalUtc = ToUtc(
                                currentDate,
                                arrival!.Value),

                            PlannedDepartureUtc = ToUtc(
                                currentDate,
                                departure.Value),

                            Warnings =
                                stopWarnings.ToArray()
                        });

                    warnings.AddRange(stopWarnings);

                    // The break is scheduled after leaving the attraction;
                    // it must not inflate the visit's departure timestamp.
                    cursor = departure.Value + scheduledBreak;

                    activitySeconds = applyBreak
                        ? 0
                        : nextActivitySeconds;

                    if (isLastStop)
                    {
                        destinationArrivalUtc = ToUtc(
                            currentDate,
                            requiredEnd);
                    }

                    break;
                }

                if (currentDate >= endDate)
                {
                    return Failure(
                        $"Unable to schedule " +
                        $"{stop.AttractionName} " +
                        "within the selected trip dates. " +
                        "Change dates, stops or visit times.");
                }

                bool previousStopExists =
                    days.Count > 0 ||
                    currentStops.Count > 0;

                if (previousStopExists &&
                    !options.AllowOvernightAtPreviousStop)
                {
                    return Failure(
                        "Next-day routing requires " +
                        "an approved overnight location.");
                }

                if (currentStops.Count > 0)
                {
                    days.Add(CreateDay(
                        startDate,
                        currentDate,
                        options.DailyStart,
                        currentStops));
                }
                else
                {
                    warnings.Add(
                        $"No stops scheduled on " +
                        $"{currentDate:yyyy-MM-dd}.");
                }

                if (previousStopExists)
                {
                    warnings.Add(
                        "Next-day travel assumes the " +
                        "traveler resumes from the " +
                        "previous attraction. Confirm " +
                        "the actual overnight location.");
                }

                currentDate =
                    currentDate.AddDays(1);

                currentStops =
                    new List<ProposedTripStopDto>();

                cursor = dailyStartSeconds;
                activitySeconds = 0;
            }
        }

        if (currentStops.Count > 0)
        {
            days.Add(CreateDay(
                startDate,
                currentDate,
                options.DailyStart,
                currentStops));
        }

        return new ItineraryScheduleResult
        {
            IsComplete = true,
            Days = days.ToArray(),

            Warnings = warnings
                .Distinct()
                .ToArray(),

            DestinationArrivalUtc =
                destinationArrivalUtc
        };
    }

    private static double? FindArrivalTime(
        SchedulingStop stop,
        DateOnly date,
        double earliestArrival,
        long visitSeconds,
        List<string> warnings)
    {
        if (stop.VerifiedHours is null ||
            !stop.VerifiedHours.TryGetValue(
                date,
                out var windows) ||
            windows is null)
        {
            warnings.Add(
                $"Opening hours are unverified for " +
                $"{stop.AttractionName} on " +
                $"{date:yyyy-MM-dd}.");

            return earliestArrival;
        }

        foreach (var window in windows
            .OrderBy(x => x.OpensAt))
        {
            if (window.ClosesAt <= window.OpensAt)
            {
                throw new ValidationException(
                    "Opening windows must end " +
                    "after their start time.");
            }

            double openSeconds =
                window.OpensAt
                    .ToTimeSpan().TotalSeconds;

            double closeSeconds =
                window.ClosesAt
                    .ToTimeSpan().TotalSeconds;

            double candidateArrival = Math.Max(
                earliestArrival,
                openSeconds);

            if (candidateArrival + visitSeconds
                <= closeSeconds)
            {
                return candidateArrival;
            }
        }

        return null;
    }

    private static ProposedItineraryDayDto CreateDay(
        DateOnly tripStartDate,
        DateOnly currentDate,
        TimeOnly plannedStart,
        List<ProposedTripStopDto> stops)
    {
        return new ProposedItineraryDayDto
        {
            DayNumber =
                currentDate.DayNumber -
                tripStartDate.DayNumber + 1,

            LocalDate = currentDate,

            PlannedStartLocal = plannedStart,

            Stops = stops.ToArray(),

            Warnings = stops
                .SelectMany(x => x.Warnings)
                .Distinct()
                .ToArray()
        };
    }

    private static DateTimeOffset ToUtc(
        DateOnly date,
        double seconds)
    {
        DateTime localTime = date
            .ToDateTime(TimeOnly.MinValue)
            .AddSeconds(seconds);

        return new DateTimeOffset(
            localTime,
            SriLankaOffset).ToUniversalTime();
    }

    private static ItineraryScheduleResult Failure(
        string message)
    {
        return new ItineraryScheduleResult
        {
            IsComplete = false,
            Warnings = new[] { message }
        };
    }

    private static void ValidateInputs(
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyList<SchedulingStop> stops,
        SchedulingOptions options)
    {
        if (endDate < startDate)
        {
            throw new ValidationException(
                "EndDate must be on or after StartDate.");
        }

        if (options.DailyEnd <= options.DailyStart)
        {
            throw new ValidationException(
                "DailyEnd must be after DailyStart.");
        }

        int tripDays =
            endDate.DayNumber -
            startDate.DayNumber + 1;

        if (options.MaxTripDays <= 0 ||
            tripDays > options.MaxTripDays)
        {
            throw new ValidationException(
                "The trip exceeds the permitted date range.");
        }

        if (options.BreakAfterActivityMinutes < 0 ||
            options.BreakMinutes < 0 ||
            ((options.BreakAfterActivityMinutes == 0) !=
             (options.BreakMinutes == 0)))
        {
            throw new ValidationException(
                "Invalid break configuration.");
        }

        if (stops.Count == 0)
        {
            throw new ValidationException(
                "At least one attraction is required.");
        }

        var selectedIds = new HashSet<Guid>();

        foreach (var stop in stops)
        {
            if (stop is null || stop.AttractionId == Guid.Empty)
            {
                throw new ValidationException(
                    "Invalid attraction identifier.");
            }

            if (stop.VisitMinutes <= 0)
            {
                throw new ValidationException(
                    "Visit duration must be positive.");
            }

            if (!selectedIds.Add(stop.AttractionId))
            {
                throw new ValidationException(
                    "Duplicate attractions are not allowed.");
            }
        }
    }
}
