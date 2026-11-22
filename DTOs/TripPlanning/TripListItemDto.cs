using System;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class TripListItemDto
{
    public Guid TripId { get; init; }

    public string Title { get; init; } = string.Empty;

    public Guid DistrictId { get; init; }

    public string DistrictName { get; init; } = string.Empty;

    public DateOnly StartDate { get; init; }

    public DateOnly EndDate { get; init; }

    public string Status { get; init; } = string.Empty;

    public int TotalDays { get; init; }

    public int TotalStops { get; init; }

    public long? TotalDistanceMeters { get; init; }

    public long? TotalTravelDurationSeconds { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset UpdatedAtUtc { get; init; }
}
