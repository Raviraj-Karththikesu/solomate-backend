using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class AttractionDto
{
    public Guid AttractionId { get; init; }

    public Guid DistrictId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? Category { get; init; }

    public string? ImageUrl { get; init; }

    public double? Latitude { get; init; }

    public double? Longitude { get; init; }

    public double? DistanceKm { get; init; }

    public string? DistanceMethod { get; init; }

    public int? DefaultVisitMinutes { get; init; }

    public string? OpeningHours { get; init; }

    public string? HoursSource { get; init; }

    public string? VerificationStatus { get; init; }

    public IReadOnlyList<Guid> InterestIds { get; init; }
        = Array.Empty<Guid>();
}
