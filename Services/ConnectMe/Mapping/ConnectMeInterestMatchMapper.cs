using System;
using System.Collections.Generic;
using System.Linq;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Mapping;

/// <summary>
/// Maps the approved interest-only matching result.
/// Inputs originate from authorized active-interest
/// projections, not client-supplied matching values.
/// </summary>
public static class ConnectMeInterestMatchMapper
{
    public static TravelerInterestMatchDto CalculateAndMap(
        Guid actorId,
        Guid travelerId,
        IEnumerable<ConnectMeDiscoveryProjectionRepository
            .InterestProjection> actorInterests,
        IEnumerable<ConnectMeDiscoveryProjectionRepository
            .InterestProjection> travelerInterests)
    {
        ArgumentNullException.ThrowIfNull(actorInterests);
        ArgumentNullException.ThrowIfNull(travelerInterests);

        if (actorId == Guid.Empty ||
            travelerId == Guid.Empty ||
            actorId == travelerId)
        {
            throw new ArgumentException(
                "Distinct valid traveler identifiers are required.");
        }

        var actor = actorInterests.ToArray();
        var traveler = travelerInterests.ToArray();

        if (actor.Any(row => row.UserId != actorId) ||
            traveler.Any(row => row.UserId != travelerId))
        {
            throw new UnauthorizedAccessException(
                "Interest projection ownership mismatch.");
        }

        var result = ConnectMeInterestMatchingPolicy.Calculate(
            actor.Select(row => row.InterestId),
            traveler.Select(row => row.InterestId));

        return new TravelerInterestMatchDto
        {
            MatchPercentage = result.MatchPercentage,
            HasSufficientInterests =
                result.HasSufficientInterests,
            ActorInterestCount = result.ActorInterestCount,
            TravelerInterestCount = result.TravelerInterestCount,
            SharedInterestCount = result.SharedInterestCount,
            CombinedInterestCount = result.CombinedInterestCount,
            SharedInterestIds = Array.AsReadOnly(
                result.SharedInterestIds.ToArray()),
            InsufficientInterestsMessage =
                result.InsufficientInterestsMessage
        };
    }
}
