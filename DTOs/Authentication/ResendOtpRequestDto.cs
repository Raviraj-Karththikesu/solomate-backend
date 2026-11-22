using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Authentication;

public sealed class ResendOtpRequestDto : IValidatableObject
{
    [Required(ErrorMessage = "Challenge ID is required.")]
    public Guid? ChallengeId { get; init; }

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
