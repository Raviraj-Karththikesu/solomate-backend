using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class TravelerSearchRequestDto
{
    [StringLength(100)]
    public string? SearchTerm { get; init; }

    [StringLength(100)]
    public string? Country { get; init; }

    public List<Guid> InterestIds { get; init; } = new();

    public Guid? TripId { get; init; }

    public bool? VerifiedOnly { get; init; }

    [Range(0, 100)]
    public int? MinimumMatchPercentage { get; init; }

    public string? Cursor { get; init; }

    [Range(1, 50)]
    public int Limit { get; init; } = 20;
}