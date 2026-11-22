using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class BlockedTravelerDto
{
    public Guid TravelerId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string? ProfileImageUrl { get; init; }

    public DateTime BlockedAt { get; init; }
}