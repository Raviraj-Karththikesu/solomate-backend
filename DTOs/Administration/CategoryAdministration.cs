using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed record AdminCategoryDto(
    Guid CategoryId,
    string Name,
    string Slug,
    bool IsActive,
    string? SafetyRuleCode,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    byte[] Version);

public sealed class AdminCategoryQuery
{
    [StringLength(100)]
    public string? Search { get; init; }

    public bool? IsActive { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdminCategoryCreateRequest
{
    [Required, StringLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required, StringLength(100)]
    [RegularExpression(@"^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    public string Slug { get; init; } = string.Empty;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdminCategoryUpdateRequest
{
    [Required, StringLength(100)]
    public string Name { get; init; } = string.Empty;

    [Required, MinLength(8), MaxLength(8)]
    public byte[] ExpectedVersion { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AdminCategoryStatusRequest
{
    [Required]
    public bool? IsActive { get; init; }

    [Required, MinLength(8), MaxLength(8)]
    public byte[] ExpectedVersion { get; init; } = [];
}
