using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class VerifyOtpRequestDto : IValidatableObject
{
    [Required(ErrorMessage = "Challenge ID is required.")]
    public Guid? ChallengeId { get; init; }

    [Required(ErrorMessage = "OTP code is required.")]
    [RegularExpression(
        @"\A[0-9]{6}\z",
        ErrorMessage = "OTP must contain exactly six digits.")]
    public string Code { get; init; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (ChallengeId == Guid.Empty)
        {
            yield return new ValidationResult(
                "Invalid challenge ID.",
                new[] { nameof(ChallengeId) });
        }
    }
}
