using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class RefreshTokenRequestDto
{
    [Required(ErrorMessage = "Refresh token is required.")]
    public string RefreshToken { get; init; } = string.Empty;
}
