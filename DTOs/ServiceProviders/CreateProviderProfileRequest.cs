using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Solo_Mate_backend.DTOs.ServiceProviders;

[JsonUnmappedMemberHandling(
    JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateProviderProfileRequest
{
    [Required]
    [StringLength(150)]
    public string? BusinessName { get; init; }

    [StringLength(2000)]
    public string? Description { get; init; }
}