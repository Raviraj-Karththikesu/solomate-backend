namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class OtpChallengeResponseDto
{
    public bool UsesEmailLink { get; set; }

    public Guid ChallengeId { get; init; }

    public string Purpose { get; init; } = string.Empty;

    public string Channel { get; init; } = string.Empty;

    public string DestinationMasked { get; init; } = string.Empty;

    public DateTime ExpiresAt { get; init; }

    public DateTime ResendAvailableAt { get; init; }
}
