namespace Solo_Mate_backend.Models;

public class Profile
{
    public Guid UserId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string CountryCode { get; set; } = string.Empty;

    public string? City { get; set; }

    public string? Bio { get; set; }

    public string? PhotoMediaKey { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
