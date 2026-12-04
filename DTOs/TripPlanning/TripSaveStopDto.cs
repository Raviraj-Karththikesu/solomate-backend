using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class TripSaveStopDto : IValidatableObject
{
    [Required]
    public Guid? AttractionId { get; init; }

    [StringLength(512)]
    public string? GooglePlaceId { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int? DayNumber { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int? SortOrder { get; init; }

    [Required]
    [Range(1, int.MaxValue)]
    public int? VisitMinutes { get; init; }

    [StringLength(500)]
    public string? Notes { get; init; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (AttractionId == Guid.Empty)
        {
            yield return new ValidationResult(
                "AttractionId must not be empty.",
                new[] { nameof(AttractionId) });
        }
    }
}
