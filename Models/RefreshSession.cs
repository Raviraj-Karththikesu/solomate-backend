namespace Solo_Mate_backend.Models;

public class RefreshSession
{
    public Guid SessionId { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public byte[] TokenHash { get; set; } = Array.Empty<byte>();

    public Guid TokenFamilyId { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public Guid? ReplacedBySessionId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string? DeviceMeta { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
