namespace Solo_Mate_backend.Models;

public class DiscoveryPreference
{
    public Guid UserId { get; set; }

    public bool DiscoveryEnabled { get; set; }

    public bool ShowOnlineStatus { get; set; }

    public bool NearMeEnabled { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
