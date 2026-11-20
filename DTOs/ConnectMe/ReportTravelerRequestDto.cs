using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ReportTravelerRequestDto
{
    [Required]
    public Guid? TravelerId { get; init; }

    [Required]
    public string Category { get; init; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; init; }

    public List<Guid> EvidenceMessageIds { get; init; } = new();
}