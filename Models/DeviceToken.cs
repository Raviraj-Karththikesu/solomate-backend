namespace Solo_Mate_backend.Models;

public class DeviceToken
{
    public Guid DeviceTokenId { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    // Stable authentication session-family identity.
    // This is not the rotating RefreshSession primary key.
    public Guid SessionFamilyId { get; set; }

    public Guid RegistrationGeneration { get; set; }

    public string InstallationId { get; set; } = string.Empty;

    public string Platform { get; set; } = "android";

    // Encrypted token data only. Never persist plaintext tokens.
    public byte[] ProtectedToken { get; set; } = Array.Empty<byte>();

    public byte[] TokenHash { get; set; } = Array.Empty<byte>();

    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset LastSeenAt { get; set; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
