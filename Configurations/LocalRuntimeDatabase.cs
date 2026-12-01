namespace Solo_Mate_backend.Configurations;

/// <summary>
/// Development-only override that lets the module database guards accept one shared,
/// already-approved catalogue so every traveler module can run in a single host
/// (a signed-in traveler needs Home, Profile, Trip Planning, Connect Me and HelpMe
/// on the same database). Each guard still verifies the server, integrated security,
/// the catalogue identity and the exact Release 08 migration history.
///
/// Set <c>LocalRuntime:DatabaseName</c> (environment: <c>LocalRuntime__DatabaseName</c>).
/// It is ignored outside Development, so production behaviour is unchanged.
/// </summary>
public static class LocalRuntimeDatabase
{
    public const string ConfigKey = "LocalRuntime:DatabaseName";

    public static string? Resolve(IConfiguration configuration, bool isDevelopment)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (!isDevelopment)
        {
            return null;
        }

        var name = configuration[ConfigKey];
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        if (name != name.Trim() || name.Length > 128 || name.Any(char.IsControl))
        {
            throw new InvalidOperationException("LocalRuntime:DatabaseName is invalid.");
        }

        return name;
    }
}
