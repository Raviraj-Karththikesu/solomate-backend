using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class TripDetailsDto
{
    public Guid TripId { get; init; }

    public Guid UserId { get; init; }

    public string Title { get; init; } = string.Empty;

    public Guid DistrictId { get; init; }

    public string DistrictName { get; init; } = string.Empty;

    public LocationDetailsDto? StartPoint { get; init; }

    public LocationDetailsDto? Destination { get; init; }

    public DateOnly StartDate { get; init; }

    public DateOnly EndDate { get; init; }

    public string Status { get; init; } = string.Empty;

    public string? TravelMode { get; init; }

    public IReadOnlyList<Guid> InterestIds { get; init; }
        = Array.Empty<Guid>();

    public IReadOnlyList<ItineraryDayDto> Days { get; init; }
        = Array.Empty<ItineraryDayDto>();

    public TripSummaryDto Summary { get; init; } = new();

    public IReadOnlyList<string> Warnings { get; init; }
        = Array.Empty<string>();

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset UpdatedAtUtc { get; init; }

    public byte[] RowVersion { get; init; }
        = Array.Empty<byte>();
}

public sealed class LocationDetailsDto
{
    public Guid? LocationId { get; init; }

    public string? Name { get; init; }

    public string? Source { get; init; }

    public double? Latitude { get; init; }

    public double? Longitude { get; init; }
}

public sealed class TripSummaryDto
{
    public int TotalDays { get; init; }

    public int TotalStops { get; init; }

    public long? TotalDistanceMeters { get; init; }

    public long? TotalTravelDurationSeconds { get; init; }

    public long TotalVisitMinutes { get; init; }

    public DateTimeOffset? LastCalculatedAtUtc { get; init; }
}
