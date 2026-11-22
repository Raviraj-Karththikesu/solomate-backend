namespace Solo_Mate_backend.Models;

public class ProviderProfile
{
    public Guid ProviderId { get; set; } = Guid.NewGuid();

    public Guid OwnerUserId { get; set; }

    public string BusinessName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Status { get; set; } = "Draft";

    public DateTimeOffset? SubmittedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
