using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class LocationPayloadDto
{
    [Required]
    [Range(-90.0, 90.0)]
    public double? Latitude { get; init; }

    [Required]
    [Range(-180.0, 180.0)]
    public double? Longitude { get; init; }

    [StringLength(100)]
    public string? Label { get; init; }
}