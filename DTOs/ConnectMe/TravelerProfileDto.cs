using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class TravelerProfileDto
{
    public Guid UserId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string? ProfileImageUrl { get; init; }

    public string? Country { get; init; }

    public string? Bio { get; init; }

    public List<string> Interests { get; init; } = new();

    public int? MatchPercentage { get; init; }

    public bool EmailVerified { get; init; }

    public string ConnectionStatus { get; init; } = string.Empty;
}