namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class PasswordRecoveryChallengeResponseDto
{
    public bool UsesEmailLink { get; set; }

    public required Guid ChallengeId { get; init; }

    public required DateTime ExpiresAt { get; init; }

    public required DateTime ResendAvailableAt { get; init; }

    public string Message { get; init; } =
        "If the account is eligible, a recovery code will be sent.";
}
