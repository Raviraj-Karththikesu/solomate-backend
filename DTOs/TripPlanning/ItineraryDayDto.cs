using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class ItineraryDayDto
{
    public Guid DayId { get; init; }

    public Guid TripId { get; init; }

    public int DayNumber { get; init; }

    public DateOnly LocalDate { get; init; }

    public TimeOnly? PlannedStartLocal { get; init; }

    public string? Notes { get; init; }

    public bool IsActive { get; init; }

    public IReadOnlyList<TripStopDto> Stops { get; init; }
        = Array.Empty<TripStopDto>();
}
