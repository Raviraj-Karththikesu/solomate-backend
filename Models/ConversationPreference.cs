namespace Solo_Mate_backend.Models;

public class ConversationPreference
{
    public Guid ConnectionId { get; set; }

    public Guid UserId { get; set; }

    public bool IsPinned { get; set; }

    public DateTimeOffset? PinnedAt { get; set; }

    public bool IsMuted { get; set; }

    public bool IsArchived { get; set; }

    public bool MarkedUnread { get; set; }

    public bool HiddenFromInbox { get; set; }

    public long LastClearedSequence { get; set; }

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
