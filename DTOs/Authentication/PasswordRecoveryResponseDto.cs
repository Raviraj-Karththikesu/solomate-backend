namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class PasswordRecoveryResponseDto
{
    public string ResetToken { get; init; } = string.Empty;

    public DateTime ExpiresAt { get; init; }
}
