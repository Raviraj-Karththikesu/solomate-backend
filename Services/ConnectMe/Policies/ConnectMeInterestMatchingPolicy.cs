using System;
using System.Collections.Generic;
using System.Linq;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

/// <summary>
/// Approved interest-only Jaccard similarity policy.
///
/// Inputs must be canonical active interest identifiers
/// obtained from trusted persisted profile interests.
///
/// No location, destination, dates, identity attributes,
/// reviews or external matching services are used.
/// </summary>
public static class ConnectMeInterestMatchingPolicy
{
    public sealed record MatchResult(
        int? MatchPercentage,
        bool HasSufficientInterests,
        int ActorInterestCount,
        int TravelerInterestCount,
        int SharedInterestCount,
        int CombinedInterestCount,
        IReadOnlyList<Guid> SharedInterestIds,
        string? InsufficientInterestsMessage);

    public static MatchResult Calculate(
        IEnumerable<Guid> actorActiveInterestIds,
        IEnumerable<Guid> travelerActiveInterestIds)
    {
        ArgumentNullException.ThrowIfNull(
            actorActiveInterestIds);

        ArgumentNullException.ThrowIfNull(
            travelerActiveInterestIds);

        var actor = actorActiveInterestIds
            .Where(id => id != Guid.Empty)
            .ToHashSet();

        var traveler = travelerActiveInterestIds
            .Where(id => id != Guid.Empty)
            .ToHashSet();

        var shared = actor
            .Intersect(traveler)
            .OrderBy(id => id)
            .ToArray();

        int combinedCount = actor
            .Union(traveler)
            .Count();

        bool sufficient =
            actor.Count > 0 &&
            traveler.Count > 0;

        int? percentage = sufficient
            ? (int)Math.Round(
                (decimal)shared.Length /
                combinedCount * 100m,
                0,
                MidpointRounding.AwayFromZero)
            : null;

        return new MatchResult(
            percentage,
            sufficient,
            actor.Count,
            traveler.Count,
            shared.Length,
            combinedCount,
            Array.AsReadOnly(shared),
            sufficient
                ? null
                : "Not enough interests to compare");
    }
}
