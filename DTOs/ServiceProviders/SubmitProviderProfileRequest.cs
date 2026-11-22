using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class SubmitProviderProfileRequest
{
    [Required]
    public string? ExpectedVersion { get; init; }
}
