using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class BlockTravelerRequestDto
{
    [Required]
    public Guid? TravelerId { get; init; }
}