namespace Solo_Mate_backend.Services.HelpMe.Configuration;

/// <summary>
/// Project-lead-approved initial development defaults.
///
/// These are configurable inputs, not permanent
/// production limits.
/// </summary>
public static class HelpMeMatchingDefaults
{
    private static readonly double[] DefaultSearchRadiiKm = { 2.0, 5.0, 10.0 };

    public static HelpMeMatchingOptions Create() => Create(DefaultSearchRadiiKm);

    /// <summary>
    /// Uses HelpMe:Matching:SearchRadiiKm when set (one strictly increasing
    /// radius per round, e.g. 5, 20, 40); otherwise the defaults above.
    /// </summary>
    public static HelpMeMatchingOptions Create(Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        var configured = configuration.GetSection("HelpMe:Matching:SearchRadiiKm").Get<double[]>();
        return Create(configured is { Length: > 0 } ? configured : DefaultSearchRadiiKm);
    }

    private static HelpMeMatchingOptions Create(double[] searchRadiiKm)
    {
        return new HelpMeMatchingOptions(
            searchRadiiKm: searchRadiiKm,
            maximumMatchingRounds: searchRadiiKm.Length,
            offerValidity: TimeSpan.FromSeconds(60),
            overallMatchingDeadline: TimeSpan.FromMinutes(5),
            helperHeartbeatInterval: TimeSpan.FromSeconds(30),
            availabilityFreshness: TimeSpan.FromSeconds(90),
            locationFreshness: TimeSpan.FromMinutes(2));
    }
}
