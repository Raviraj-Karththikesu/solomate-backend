namespace Solo_Mate_backend.Models;

public class PasswordResetToken
{
    public Guid ResetId { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public string Purpose { get; set; } = string.Empty;

    public byte[] TokenHash { get; set; } = Array.Empty<byte>();

    public DateTime ExpiresAt { get; set; }

    public DateTime? UsedAt { get; set; }

    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
