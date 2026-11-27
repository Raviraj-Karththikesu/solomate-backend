using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class LocationInputDto : IValidatableObject
{
    [Required]
    [RegularExpression(
        "^(manual|gps)$",
        ErrorMessage = "Source must be 'manual' or 'gps'.")]
    public string? Source { get; init; }

    [Required]
    [Range(-90.0, 90.0)]
    public double? Latitude { get; init; }

    [Required]
    [Range(-180.0, 180.0)]
    public double? Longitude { get; init; }

    // A client acknowledgement, not proof that device permission was obtained.
    // GPS collection and storage remain disabled until the full flow is approved.
    public bool GpsConsentGranted { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Source == "gps" && !GpsConsentGranted)
        {
            yield return new ValidationResult(
                "Explicit traveler consent is required for GPS coordinates.",
                new[] { nameof(GpsConsentGranted) });
        }
    }
}
