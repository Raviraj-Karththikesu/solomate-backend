using System;
using System.Collections.Generic;
using Solo_Mate_backend.DTOs.TripPlanning;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed record SchedulingOpeningWindow(
    TimeOnly OpensAt,
    TimeOnly ClosesAt);

public sealed record SchedulingStop(
    Guid AttractionId,
    string AttractionName,
    int VisitMinutes,
    long? TravelSecondsFromPrevious,
    IReadOnlyDictionary<
        DateOnly,
        IReadOnlyList<SchedulingOpeningWindow>>?
        VerifiedHours = null);

public sealed record SchedulingOptions(
    TimeOnly DailyStart,
    TimeOnly DailyEnd,
    int BreakAfterActivityMinutes,
    int BreakMinutes,
    int MaxTripDays,
    bool AllowOvernightAtPreviousStop);

public sealed class ItineraryScheduleResult
{
    public bool IsComplete { get; init; }

    public IReadOnlyList<ProposedItineraryDayDto> Days
    { get; init; }
        = Array.Empty<ProposedItineraryDayDto>();

    public IReadOnlyList<string> Warnings
    { get; init; }
        = Array.Empty<string>();

    public DateTimeOffset? DestinationArrivalUtc
    { get; init; }
}
