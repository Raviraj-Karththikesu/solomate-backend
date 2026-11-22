using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

// Shared concurrency protection.

public abstract class TripStopEditRequest
{
    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[]? RowVersion { get; init; }
}

// Add a new attraction.

public sealed class AddTripStopRequest
    : TripStopEditRequest
{
    [Required]
    public Guid? AttractionId { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int? DayNumber { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int? Position { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int? VisitMinutes { get; init; }

    [StringLength(500)]
    public string? Notes { get; init; }
}

// Remove an existing attraction stop.

public sealed class RemoveTripStopRequest
    : TripStopEditRequest
{
    [Required]
    public Guid? TripStopId { get; init; }
}

// Reorder all stops within a selected day.

public sealed class ReorderTripStopsRequest
    : TripStopEditRequest
{
    [Required]
    [Range(1, int.MaxValue)]
    public int? DayNumber { get; init; }

    [Required]
    [MinLength(1)]
    public Guid[]? OrderedTripStopIds { get; init; }
}
