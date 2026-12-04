using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class RegisterRequestDto
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(150)]
    public string FullName { get; init; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email address.")]
    [StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(128, MinimumLength = 8,
        ErrorMessage = "Password must contain 8 to 128 characters.")]
    public string Password { get; init; } = string.Empty;

    [Required(ErrorMessage = "Confirm password is required.")]
    [StringLength(128, MinimumLength = 8)]
    [Compare(nameof(Password),
        ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; init; } = string.Empty;

    /// <summary>
    /// Optional. "Traveler" (default, mobile app) or "ServiceProvider" (web
    /// portal). Administrator accounts can never be self-registered.
    /// </summary>
    [RegularExpression("^(Traveler|ServiceProvider)$",
        ErrorMessage = "Account type must be Traveler or ServiceProvider.")]
    public string? AccountType { get; init; }
}
