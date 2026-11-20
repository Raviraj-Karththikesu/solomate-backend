using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class LocationInputDto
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
}