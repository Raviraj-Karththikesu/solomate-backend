namespace Solo_Mate_backend.Models;

public class VerificationChallenge
{
    public Guid ChallengeId { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public string Purpose { get; set; } = string.Empty;

    public string Channel { get; set; } = string.Empty;

    public string DestinationMasked { get; set; } = string.Empty;

    public byte[] CodeVerifierHash { get; set; } = Array.Empty<byte>();

    public DateTime ExpiresAt { get; set; }

    public int Attempts { get; set; }

    public DateTime SentAt { get; set; } = DateTime.UtcNow;

    public DateTime? ConsumedAt { get; set; }

    public int ResendCount { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
