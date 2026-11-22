using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class CreateTravelerReviewRequestDto
{
    [Required]
    public Guid? TripId { get; init; }

    [Required]
    public Guid? RevieweeId { get; init; }

    [Required]
    public int? Rating { get; init; }

    [StringLength(500)]
    public string? Comment { get; init; }
}