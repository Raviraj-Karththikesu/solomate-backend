using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.ConnectMe;

/// <summary>
/// Approved profile-interest compatibility details.
/// No private trip, location or contact information.
/// </summary>
public sealed class TravelerInterestMatchDto
{
    public int? MatchPercentage { get; init; }

    public bool HasSufficientInterests { get; init; }

    public int ActorInterestCount { get; init; }

    public int TravelerInterestCount { get; init; }

    public int SharedInterestCount { get; init; }

    public int CombinedInterestCount { get; init; }

    public IReadOnlyList<Guid> SharedInterestIds { get; init; }
        = Array.Empty<Guid>();

    public string? InsufficientInterestsMessage { get; init; }
}
