using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class ChangePasswordRequestDto
{
    [Required(ErrorMessage = "Current password is required.")]
    [StringLength(128, MinimumLength = 1,
        ErrorMessage = "Current password is required.")]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = "New password is required.")]
    [StringLength(128, MinimumLength = 8,
        ErrorMessage = "Password must contain 8 to 128 characters.")]
    public string NewPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = "Confirm password is required.")]
    [StringLength(128, MinimumLength = 8)]
    [Compare(nameof(NewPassword),
        ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; init; } = string.Empty;
}
