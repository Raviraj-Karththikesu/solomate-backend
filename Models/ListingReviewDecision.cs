namespace Solo_Mate_backend.Models;

public class ListingReviewDecision
{
    public Guid DecisionId { get; init; } = Guid.NewGuid();

    public Guid ListingId { get; init; }

    public Guid AdminUserId { get; init; }

    public string Decision { get; init; } = string.Empty;

    public string Reason { get; init; } = string.Empty;

    public string? InternalNotes { get; init; }

    public byte[] ExpectedVersion { get; init; }
        = Array.Empty<byte>();

    public DateTimeOffset CreatedAt { get; init; }
        = DateTimeOffset.UtcNow;
}
