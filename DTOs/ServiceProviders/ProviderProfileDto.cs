namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class ProviderProfileDto
{
    public Guid ProviderId { get; init; }

    public string BusinessName { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string Status { get; init; } = string.Empty;

    public string Version { get; init; } = string.Empty;

    public IReadOnlyList<string> AllowedEditFields { get; init; }
        = Array.Empty<string>();

    public string? ReviewFeedback { get; init; }
}
