namespace Solo_Mate_backend.Models;

public class HelperAvailability
{
    public Guid HelperUserId { get; set; }

    public bool IsAvailable { get; set; }

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    public DateTimeOffset? LocationCapturedAt { get; set; }

    public DateTimeOffset? LastAvailabilityAt { get; set; }

    public DateTimeOffset? LastHeartbeatAt { get; set; }

    public bool LocationSharingConsent { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
