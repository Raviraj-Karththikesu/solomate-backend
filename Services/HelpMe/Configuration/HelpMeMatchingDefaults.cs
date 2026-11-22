namespace Solo_Mate_backend.Services.HelpMe.Configuration;

/// <summary>
/// Project-lead-approved initial development defaults.
///
/// These are configurable inputs, not permanent
/// production limits.
/// </summary>
public static class HelpMeMatchingDefaults
{
    public static HelpMeMatchingOptions Create()
    {
        return new HelpMeMatchingOptions(
            searchRadiiKm: new double[]
            {
                2.0,
                5.0,
                10.0
            },
            maximumMatchingRounds: 3,
            offerValidity: TimeSpan.FromSeconds(60),
            overallMatchingDeadline: TimeSpan.FromMinutes(5),
            helperHeartbeatInterval: TimeSpan.FromSeconds(30),
            availabilityFreshness: TimeSpan.FromSeconds(90),
            locationFreshness: TimeSpan.FromMinutes(2));
    }
}
