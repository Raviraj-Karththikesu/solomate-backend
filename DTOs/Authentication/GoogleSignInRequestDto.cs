using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class GoogleSignInRequestDto
{
    [Required(ErrorMessage = "Google ID token is required.")]
    public string IdToken { get; init; } = string.Empty;
}
