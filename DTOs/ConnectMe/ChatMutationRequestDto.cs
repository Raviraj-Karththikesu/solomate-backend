using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

/// <summary>
/// Version-aware personal chat mutation.
///
/// Null or omitted ExpectedVersion explicitly requests
/// initialization of a missing preference record.
///
/// Existing preferences require canonical Base64
/// encoding of the current eight-byte SQL rowversion.
/// </summary>
public sealed class ChatMutationRequestDto
{
    [Required]
    public Guid? OperationId { get; init; }

    public string? ExpectedVersion { get; init; }
}
