namespace Solo_Mate_backend.DTOs.ConnectMe;

/// <summary>
/// The caller's own Connect Me discovery settings. A traveler is visible to others
/// only while <see cref="DiscoveryEnabled"/> is true (and has a profile).
/// </summary>
public sealed class DiscoveryPreferencesDto
{
    public bool DiscoveryEnabled { get; init; }

    public bool ShowOnlineStatus { get; init; }

    public bool NearMeEnabled { get; init; }
}
