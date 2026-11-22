using Solo_Mate_backend.Enums;

namespace Solo_Mate_backend.Models;

public class HelpOffer
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid HelpRequestId { get; set; }

    public Guid HelperUserId { get; set; }

    public int MatchingRound { get; set; }

    public HelpOfferStatus Status { get; set; }
        = HelpOfferStatus.Pending;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RespondedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
