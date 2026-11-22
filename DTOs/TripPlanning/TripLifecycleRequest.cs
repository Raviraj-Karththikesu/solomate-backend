using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class TripLifecycleRequest
{
    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[]? RowVersion { get; init; }
}