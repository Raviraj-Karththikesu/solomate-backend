namespace Solo_Mate_backend.Models;

public class ProviderProfile
{
    public Guid ProviderId { get; set; } = Guid.NewGuid();

    public Guid OwnerUserId { get; set; }

    public string BusinessName { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>The service category the business mainly offers (optional).</summary>
    public Guid? CategoryId { get; set; }

    /// <summary>Where travelers can find the business, e.g. "Peradeniya Road, Kandy".</summary>
    public string? LocationLabel { get; set; }

    public string? ContactEmail { get; set; }

    public string? ContactPhone { get; set; }

    public string Status { get; set; } = "Draft";

    public DateTimeOffset? SubmittedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
