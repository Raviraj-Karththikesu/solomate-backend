using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ConnectionResponseDto
{
    public Guid ConnectionId { get; init; }

    public Guid TravelerId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string? ProfileImageUrl { get; init; }

    public bool EmailVerified { get; init; }

    public DateTime ConnectedAt { get; init; }

    public string Status { get; init; } = string.Empty;
}