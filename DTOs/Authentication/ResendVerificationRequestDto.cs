using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Authentication;

/// <summary>
/// Requests a new email-verification code for an account that registered but has
/// not verified yet (for example after leaving the OTP screen).
/// </summary>
public sealed class ResendVerificationRequestDto
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email address.")]
    [StringLength(256)]
    public string Email { get; init; } = string.Empty;
}
