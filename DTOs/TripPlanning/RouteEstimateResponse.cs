using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class RouteEstimateResponse
{
    public string RouteStatus { get; init; } = "Unavailable";

    public string ItineraryStatus { get; init; } = "NotGenerated";

    public string? TravelMode { get; init; }

    public string? Source { get; init; }

    public long? DistanceMeters { get; init; }

    public long? DurationSeconds { get; init; }

    public string? EncodedPolyline { get; init; }

    public IReadOnlyList<RouteLegDto> LegResults { get; init; }
        = Array.Empty<RouteLegDto>();

    public IReadOnlyList<ProposedItineraryDayDto> ProposedDays
    { get; init; }
        = Array.Empty<ProposedItineraryDayDto>();

    public DateTimeOffset? DestinationArrivalUtc { get; init; }

    public IReadOnlyList<string> Warnings { get; init; }
        = Array.Empty<string>();

    public DateTimeOffset CalculatedAtUtc { get; init; }
}

public sealed class RouteLegDto
{
    public int LegNumber { get; init; }

    public Guid? FromAttractionId { get; init; }

    public Guid? ToAttractionId { get; init; }

    public string Status { get; init; } = "Unavailable";

    public long? DistanceMeters { get; init; }

    public long? DurationSeconds { get; init; }
}

public sealed class ProposedItineraryDayDto
{
    public int DayNumber { get; init; }

    public DateOnly LocalDate { get; init; }

    public TimeOnly? PlannedStartLocal { get; init; }

    public IReadOnlyList<ProposedTripStopDto> Stops { get; init; }
        = Array.Empty<ProposedTripStopDto>();

    public IReadOnlyList<string> Warnings { get; init; }
        = Array.Empty<string>();
}

public sealed class ProposedTripStopDto
{
    public Guid AttractionId { get; init; }

    public string AttractionName { get; init; } = string.Empty;

    public int SortOrder { get; init; }

    public int VisitMinutes { get; init; }

    public DateTimeOffset? PlannedArrivalUtc { get; init; }

    public DateTimeOffset? PlannedDepartureUtc { get; init; }

    public IReadOnlyList<string> Warnings { get; init; }
        = Array.Empty<string>();
}