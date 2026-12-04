using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed record TripWriteLocation(
    decimal Latitude,
    decimal Longitude,
    string Source);

public sealed record TripWriteStop(
    Guid AttractionId,
    int SortOrder,
    int VisitMinutes,
    string? Notes,
    string? GooglePlaceId = null);

public sealed record TripWriteDay(
    int DayNumber,
    DateOnly LocalDate,
    IReadOnlyList<TripWriteStop> Stops);

public sealed record TripWritePlan(
    string Title,
    Guid DistrictId,
    TripWriteLocation StartPoint,
    TripWriteLocation Destination,
    DateOnly StartDate,
    DateOnly EndDate,
    string TravelMode,
    IReadOnlyList<Guid> InterestIds,
    IReadOnlyList<TripWriteDay> Days,
    IReadOnlyList<byte>? ExpectedVersion);

// Server-generated scheduling information.

public sealed record TripWriteStopSchedule(
    Guid AttractionId,
    DateTimeOffset? PlannedArrivalUtc,
    DateTimeOffset? PlannedDepartureUtc);

public sealed record TripWriteDaySchedule(
    int DayNumber,
    TimeOnly PlannedStartLocal,
    IReadOnlyList<TripWriteStopSchedule> Stops);
