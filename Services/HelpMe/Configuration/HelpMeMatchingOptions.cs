using System.Collections.ObjectModel;

namespace Solo_Mate_backend.Services.HelpMe.Configuration;

/// <summary>
/// Database-independent HelpMe matching configuration.
/// All distances represent straight-line kilometres.
/// </summary>
public sealed class HelpMeMatchingOptions
{
    public HelpMeMatchingOptions(
        IEnumerable<double> searchRadiiKm,
        int maximumMatchingRounds,
        TimeSpan offerValidity,
        TimeSpan overallMatchingDeadline,
        TimeSpan helperHeartbeatInterval,
        TimeSpan availabilityFreshness,
        TimeSpan locationFreshness)
    {
        ArgumentNullException.ThrowIfNull(searchRadiiKm);

        var radii = searchRadiiKm.ToArray();

        if (maximumMatchingRounds <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumMatchingRounds));
        }

        if (radii.Length != maximumMatchingRounds)
        {
            throw new ArgumentException(
                "Each matching round requires one search radius.",
                nameof(searchRadiiKm));
        }

        for (var index = 0; index < radii.Length; index++)
        {
            var radius = radii[index];

            if (!double.IsFinite(radius) || radius <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(searchRadiiKm),
                    "Search radii must be finite and positive.");
            }

            if (index > 0 && radius <= radii[index - 1])
            {
                throw new ArgumentException(
                    "Search radii must be strictly increasing.",
                    nameof(searchRadiiKm));
            }
        }

        RequirePositive(
            offerValidity,
            nameof(offerValidity));

        RequirePositive(
            overallMatchingDeadline,
            nameof(overallMatchingDeadline));

        RequirePositive(
            helperHeartbeatInterval,
            nameof(helperHeartbeatInterval));

        RequirePositive(
            availabilityFreshness,
            nameof(availabilityFreshness));

        RequirePositive(
            locationFreshness,
            nameof(locationFreshness));

        if (offerValidity > overallMatchingDeadline)
        {
            throw new ArgumentException(
                "Offer validity cannot exceed the matching deadline.",
                nameof(offerValidity));
        }

        if (helperHeartbeatInterval > availabilityFreshness)
        {
            throw new ArgumentException(
                "Heartbeat interval cannot exceed availability freshness.",
                nameof(helperHeartbeatInterval));
        }

        SearchRadiiKm = Array.AsReadOnly(radii);

        MaximumMatchingRounds = maximumMatchingRounds;

        OfferValidity = offerValidity;

        OverallMatchingDeadline = overallMatchingDeadline;

        HelperHeartbeatInterval = helperHeartbeatInterval;

        AvailabilityFreshness = availabilityFreshness;

        LocationFreshness = locationFreshness;
    }

    public ReadOnlyCollection<double> SearchRadiiKm { get; }

    public int MaximumMatchingRounds { get; }

    public TimeSpan OfferValidity { get; }

    public TimeSpan OverallMatchingDeadline { get; }

    public TimeSpan HelperHeartbeatInterval { get; }

    public TimeSpan AvailabilityFreshness { get; }

    public TimeSpan LocationFreshness { get; }

    public double GetRadiusForRound(int roundNumber)
    {
        if (roundNumber < 1 ||
            roundNumber > MaximumMatchingRounds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(roundNumber));
        }

        return SearchRadiiKm[roundNumber - 1];
    }

    private static void RequirePositive(
        TimeSpan value,
        string parameterName)
    {
        if (value <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                "Duration must be positive.");
        }
    }
}
