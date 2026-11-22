using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Administration;

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed class ReportStartReviewRequest
{
    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[]? ExpectedVersion { get; init; }
}
