namespace Solo_Mate_backend.Models;

public class ProviderDocument
{
    public Guid DocumentId { get; set; } = Guid.NewGuid();

    public Guid ProviderId { get; set; }

    public string DocumentType { get; set; } = string.Empty;

    public string StorageKey { get; set; } = string.Empty;

    public DateTimeOffset? ExpiresAt { get; set; }
}
