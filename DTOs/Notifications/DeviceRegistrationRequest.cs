using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Notifications;

public sealed class DeviceRegistrationRequest
{
    [Required]
    public string Token { get; init; } = string.Empty;

    [Required]
    public string Platform { get; init; } = string.Empty;
}