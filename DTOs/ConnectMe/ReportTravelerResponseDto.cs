using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ReportTravelerResponseDto
{
    public Guid ReportId { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTime CreatedAt { get; init; }
}