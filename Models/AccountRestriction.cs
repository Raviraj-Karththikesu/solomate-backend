namespace Solo_Mate_backend.Models;

public sealed class AccountRestriction
{
    public Guid RestrictionId { get; init; } = Guid.NewGuid();

    public Guid UserId { get; init; }

    public Guid AdminUserId { get; init; }

    public string Reason { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset? EndedAt { get; set; }

    public Guid? EndedByAdminUserId { get; set; }

    public string? EndReason { get; set; }

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
