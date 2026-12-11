using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AdminProviderQuery
{
    [StringLength(150)]
    public string? Search { get; init; }
    [RegularExpression("^(Draft|PendingReview|Approved|ChangesRequested|Rejected|Suspended)$")]
    public string? Status { get; init; }
    [Required, RegularExpression("^(newest|oldest)$")]
    public string Sort { get; init; } = "newest";
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;
    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

public sealed record AdminProviderDto(Guid ProviderId, string BusinessName, string Status,
    DateTimeOffset UpdatedAt, byte[] Version,
    Guid? OwnerUserId = null, bool OwnerIsActive = true);

/// <summary>Suspend, reinstate, approve or reopen a provider outside the review queue.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdminProviderStatusRequest
{
    [Required, RegularExpression("^(Approved|Suspended|ChangesRequested)$")]
    public required string TargetStatus { get; init; }
    [Required, StringLength(1000)]
    public required string Reason { get; init; }
    [Required, MinLength(8), MaxLength(8)]
    public required byte[] ExpectedVersion { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdminProviderReviewRequest
{
    [Required, RegularExpression("^(Approved|ChangesRequested|Rejected)$")]
    public required string Decision { get; init; }
    [Required, StringLength(1000)]
    public required string Reason { get; init; }
    [Required, MinLength(8), MaxLength(8)]
    public required byte[] ExpectedVersion { get; init; }
}
