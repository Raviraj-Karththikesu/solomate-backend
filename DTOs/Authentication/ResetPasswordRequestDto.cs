using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class ResetPasswordRequestDto
{
    [Required(ErrorMessage = "Reset token is required.")]
    public string ResetToken { get; init; } = string.Empty;

    [Required(ErrorMessage = "New password is required.")]
    [StringLength(128, MinimumLength = 15,
        ErrorMessage = "Password must contain 15 to 128 characters.")]
    public string NewPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = "Confirm password is required.")]
    [StringLength(128, MinimumLength = 15)]
    [Compare(nameof(NewPassword),
        ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; init; } = string.Empty;
}
