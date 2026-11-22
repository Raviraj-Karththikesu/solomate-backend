using Solo_Mate_backend.Enums;

namespace Solo_Mate_backend.Models;

public class HelpRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid RequesterUserId { get; set; }

    public string CategoryCode { get; set; } = string.Empty;

    public string UrgencyCode { get; set; } = string.Empty;

    public string Details { get; set; } = string.Empty;

    public HelpRequestStatus Status { get; set; }
        = HelpRequestStatus.Searching;

    public string? LocationLabel { get; set; }

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    public DateTimeOffset? LocationCapturedAt { get; set; }

    public bool LocationSharingConsent { get; set; }

    public bool IsLocationSharingActive { get; set; }

    public int MatchingRound { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
