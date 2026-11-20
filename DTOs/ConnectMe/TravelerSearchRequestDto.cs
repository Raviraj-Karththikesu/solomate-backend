using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class TravelerSearchRequestDto
{
    [StringLength(100)]
    public string? SearchTerm { get; init; }

    [StringLength(100)]
    public string? Country { get; init; }

    [StringLength(100)]
    public string? Interest { get; init; }

    public Guid? TripId { get; init; }

    public bool? VerifiedOnly { get; init; }

    [Range(0, 100)]
    public int? MinimumMatchPercentage { get; init; }

    [Range(1, int.MaxValue)]
    public int PageNumber { get; init; } = 1;

    [Range(1, 50)]
    public int PageSize { get; init; } = 20;
}