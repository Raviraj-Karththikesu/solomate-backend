using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed class TripWritePlanFactory
{
    private readonly TripWriteValidator _validator;

    public TripWritePlanFactory(
        TripWriteValidator validator)
    {
        _validator = validator;
    }

    public async Task<TripWritePlan> BuildAsync(
        TripWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        // Validate input and shared catalogue references.

        await _validator.ValidateAsync(
            request,
            cancellationToken);

        DateOnly startDate =
            request.StartDate.GetValueOrDefault();

        DateOnly endDate =
            request.EndDate.GetValueOrDefault();

        Guid districtId =
            request.DistrictId.GetValueOrDefault();

        // Normalize origin and destination coordinates.

        var startPoint = MapLocation(
            request.StartPoint!);

        var destination = MapLocation(
            request.Destination!);

        // Group selected attractions by day.

        var days = new List<TripWriteDay>();

        var groupedStops = request.Stops!
            .Select(stop => stop!)
            .GroupBy(stop =>
                stop.DayNumber.GetValueOrDefault())
            .OrderBy(group => group.Key);

        foreach (var group in groupedStops)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            int dayNumber = group.Key;

            DateOnly localDate =
                startDate.AddDays(dayNumber - 1);

            // Preserve the traveler's selected order.

            var stops = group
                .OrderBy(stop => stop.SortOrder)
                .Select(stop =>
                    new TripWriteStop(
                        stop.AttractionId.GetValueOrDefault(),
                        stop.SortOrder.GetValueOrDefault(),
                        stop.VisitMinutes.GetValueOrDefault(),
                        stop.Notes, stop.GooglePlaceId))
                .ToArray();

            days.Add(
                new TripWriteDay(
                    dayNumber,
                    localDate,
                    Array.AsReadOnly(stops)));
        }

        // Copy selected interests.

        var interestIds = request.InterestIds?
            .Distinct()
            .OrderBy(id => id)
            .ToArray() ?? Array.Empty<Guid>();

        // Preserve the expected database version on updates.

        IReadOnlyList<byte>? expectedVersion = null;

        if (request is UpdateTripRequest updateRequest)
        {
            expectedVersion = Array.AsReadOnly(
                updateRequest.RowVersion!.ToArray());
        }

        return new TripWritePlan(
            Title: request.Title!.Trim(),

            DistrictId: districtId,

            StartPoint: startPoint,

            Destination: destination,

            StartDate: startDate,

            EndDate: endDate,

            TravelMode: request.TravelMode!.Trim(),

            InterestIds:
                Array.AsReadOnly(interestIds),

            Days: days.AsReadOnly(),

            ExpectedVersion: expectedVersion);
    }

    private static TripWriteLocation MapLocation(
        LocationInputDto location)
    {
        decimal latitude = decimal.Round(
            (decimal)location.Latitude!
                .GetValueOrDefault(),
            6,
            MidpointRounding.AwayFromZero);

        decimal longitude = decimal.Round(
            (decimal)location.Longitude!
                .GetValueOrDefault(),
            6,
            MidpointRounding.AwayFromZero);

        return new TripWriteLocation(
            latitude,
            longitude,
            location.Source!);
    }
}
