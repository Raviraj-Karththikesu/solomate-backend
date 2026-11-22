namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class ProviderDocumentDto
{
    public Guid DocumentId { get; init; }

    public Guid ProviderId { get; init; }

    public string DocumentType { get; init; }
        = string.Empty;

    public DateTime? ExpiresAt { get; init; }
}
