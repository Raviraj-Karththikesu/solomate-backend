using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.TripPlanning;

namespace Solo_Mate_backend.Repositories;

internal static class TripItinerarySynchronizer
{
    public static async Task SynchronizeAsync(
        AppDbContext context,
        Guid tripId,
        TripWritePlan plan,
        IReadOnlyList<TripWriteDaySchedule> schedule,
        string initialStopStatus,
        bool allowStopRemoval,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(schedule);

        cancellationToken.ThrowIfCancellationRequested();

        // This operation must run inside the parent
        // trip's atomic update transaction.

        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "An active database transaction is required.");
        }

        if (tripId == Guid.Empty)
        {
            throw new ValidationException(
                "TripId must not be empty.");
        }

        var existingDays = await context.ItineraryDays
            .AsTracking()
            .Where(day => day.TripId == tripId)
            .ToListAsync(cancellationToken);

        var existingStops = await context.TripStops
            .AsTracking()
            .Where(stop => stop.TripId == tripId)
            .ToListAsync(cancellationToken);

        var existingSelections =
            await context.ActivitySelections
                .AsTracking()
                .Where(selection =>
                    selection.TripId == tripId)
                .ToListAsync(cancellationToken);

        var plannedDays = plan.Days.ToDictionary(
            day => day.DayNumber);

        var plannedStops = plan.Days
            .SelectMany(day => day.Stops)
            .ToArray();

        var plannedAttractionIds = plannedStops
            .Select(stop => stop.AttractionId)
            .ToHashSet();

        if (plannedAttractionIds.Count !=
            plannedStops.Length)
        {
            throw new ValidationException(
                "Duplicate attractions are not allowed.");
        }

        var scheduleByDay = schedule.ToDictionary(
            day => day.DayNumber);

        var existingDaysByNumber =
            existingDays.ToDictionary(
                day => day.DayNumber);

        var existingStopsByAttraction =
            existingStops.ToDictionary(
                stop => stop.AttractionId);

        // PHASE 1:
        // Identify removed and retained attractions.

        var removedStops = existingStops
            .Where(stop =>
                !plannedAttractionIds.Contains(
                    stop.AttractionId))
            .ToArray();

        var retainedStops = existingStops
            .Where(stop =>
                plannedAttractionIds.Contains(
                    stop.AttractionId))
            .ToArray();

        if (removedStops.Length > 0 &&
            !allowStopRemoval)
        {
            throw new ValidationException(
                "Removal of existing itinerary stops " +
                "is not enabled by the approved policy.");
        }

        // PHASE 2:
        // Reserve temporary sort positions.
        //
        // SQL Server requires unique DayId + SortOrder.
        // Temporary positions prevent duplicate-key
        // errors when two stops exchange positions.

        int maximumExistingOrder = existingStops
            .Select(stop => stop.SortOrder)
            .DefaultIfEmpty(0)
            .Max();

        int maximumPlannedOrder = plannedStops
            .Select(stop => stop.SortOrder)
            .DefaultIfEmpty(0)
            .Max();

        int maximumOrder = Math.Max(
            maximumExistingOrder,
            maximumPlannedOrder);

        if (maximumOrder >
            int.MaxValue - retainedStops.Length)
        {
            throw new ValidationException(
                "Unable to allocate safe temporary " +
                "itinerary positions.");
        }

        context.TripStops.RemoveRange(removedStops);

        foreach (var stop in retainedStops)
        {
            maximumOrder++;

            stop.SortOrder = maximumOrder;
        }

        await context.SaveChangesAsync(
            cancellationToken);

        // PHASE 3:
        // Preserve existing itinerary day IDs.
        //
        // Days no longer required become inactive.
        // An existing inactive day can be reactivated.

        foreach (var existingDay in existingDays)
        {
            if (!plannedDays.ContainsKey(
                    existingDay.DayNumber))
            {
                existingDay.IsActive = false;
            }
        }

        foreach (var plannedDay in plan.Days
            .OrderBy(day => day.DayNumber))
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            var daySchedule =
                scheduleByDay[plannedDay.DayNumber];

            if (!existingDaysByNumber.TryGetValue(
                    plannedDay.DayNumber,
                    out var day))
            {
                day = new ItineraryDay
                {
                    DayId = Guid.NewGuid(),

                    TripId = tripId,

                    DayNumber =
                        plannedDay.DayNumber,

                    LocalDate =
                        plannedDay.LocalDate,

                    PlannedStartLocal =
                        daySchedule.PlannedStartLocal,

                    Notes = null,

                    IsActive = true
                };

                context.ItineraryDays.Add(day);

                existingDaysByNumber.Add(
                    day.DayNumber,
                    day);
            }
            else
            {
                day.LocalDate =
                    plannedDay.LocalDate;

                day.PlannedStartLocal =
                    daySchedule.PlannedStartLocal;

                day.IsActive = true;

                // Existing DayId and Notes
                // remain unchanged.
            }
        }

        await context.SaveChangesAsync(
            cancellationToken);

        // PHASE 4:
        // Update retained stops and create new stops.
        //
        // Retained attractions preserve TripStopId
        // even when moved to another itinerary day.

        foreach (var plannedDay in plan.Days
            .OrderBy(day => day.DayNumber))
        {
            var day =
                existingDaysByNumber[
                    plannedDay.DayNumber];

            var daySchedule =
                scheduleByDay[plannedDay.DayNumber];

            var scheduleByAttraction =
                daySchedule.Stops.ToDictionary(
                    stop => stop.AttractionId);

            foreach (var plannedStop in plannedDay.Stops
                .OrderBy(stop => stop.SortOrder))
            {
                cancellationToken
                    .ThrowIfCancellationRequested();

                var stopSchedule =
                    scheduleByAttraction[
                        plannedStop.AttractionId];

                if (!existingStopsByAttraction.TryGetValue(
                        plannedStop.AttractionId,
                        out var stop))
                {
                    stop = new TripStop
                    {
                        TripStopId = Guid.NewGuid(),

                        TripId = tripId,

                        AttractionId =
                            plannedStop.AttractionId,

                        StopStatus = initialStopStatus
                    };

                    context.TripStops.Add(stop);
                }

                stop.DayId = day.DayId;

                stop.SortOrder =
                    plannedStop.SortOrder;

                stop.VisitMinutes =
                    plannedStop.VisitMinutes;

                stop.Notes =
                    plannedStop.Notes;

                stop.PlannedArrivalUtc =
                    stopSchedule.PlannedArrivalUtc?
                        .ToUniversalTime();

                stop.PlannedDepartureUtc =
                    stopSchedule.PlannedDepartureUtc?
                        .ToUniversalTime();

                // Do not reset an existing stop's
                // TripStopId or StopStatus.
            }
        }

        // PHASE 5:
        // Synchronize selected interests.

        var requestedInterestIds =
            plan.InterestIds.ToHashSet();

        var existingInterestIds =
            existingSelections
                .Select(selection =>
                    selection.InterestId)
                .ToHashSet();

        var removedSelections =
            existingSelections
                .Where(selection =>
                    !requestedInterestIds.Contains(
                        selection.InterestId))
                .ToArray();

        context.ActivitySelections.RemoveRange(
            removedSelections);

        foreach (var interestId in requestedInterestIds)
        {
            if (existingInterestIds.Contains(
                    interestId))
            {
                continue;
            }

            context.ActivitySelections.Add(
                new ActivitySelection
                {
                    SelectionId = Guid.NewGuid(),

                    TripId = tripId,

                    InterestId = interestId,

                    CreatedAtUtc = now
                });
        }

        // The parent repository performs the final
        // SaveChangesAsync and transaction commit.
    }
}
