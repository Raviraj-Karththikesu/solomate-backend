using System;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class TripStopDto
{
    public Guid TripStopId { get; init; }

    public Guid TripId { get; init; }

    public Guid DayId { get; init; }

    public Guid AttractionId { get; init; }

    public string AttractionName { get; init; } = string.Empty;

    public int SortOrder { get; init; }

    public int VisitMinutes { get; init; }

    public DateTimeOffset? PlannedArrivalUtc { get; init; }

    public DateTimeOffset? PlannedDepartureUtc { get; init; }

    public string? Notes { get; init; }

    public string StopStatus { get; init; } = string.Empty;
}
