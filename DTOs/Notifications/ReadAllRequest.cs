using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Notifications;

public sealed class ReadAllRequest
{
    [Required]
    public string ReadAllBoundary { get; init; }
        = string.Empty;
}