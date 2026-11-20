using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class UpdateProviderProfileRequest
{
    public string? BusinessName { get; init; }

    public string? Description { get; init; }

    [Required]
    public string? ExpectedVersion { get; init; }
}
