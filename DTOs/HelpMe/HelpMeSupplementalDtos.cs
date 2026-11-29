namespace Solo_Mate_backend.DTOs.HelpMe;

// HelpMe contracts required by the Task 03 specification (help categories,
// helper skills) that the original DTO set did not include.

public sealed record HelpCategoriesResponseDto
{
    public required IReadOnlyList<string> Categories { get; init; }
    public required IReadOnlyList<string> Urgencies { get; init; }
}

public sealed record UpdateHelperSkillsRequestDto
{
    public required IReadOnlyList<string> CategoryCodes { get; init; }
    public required string IdempotencyKey { get; init; }
}

public sealed record HelperSkillsResponseDto
{
    public required IReadOnlyList<string> CategoryCodes { get; init; }
}

/// <summary>Body for routed HelpMe mutations; the resource id comes from the route.</summary>
public sealed record HelpReasonedRequestDto
{
    public string? Reason { get; init; }
    public required string ExpectedVersion { get; init; }
    public required string IdempotencyKey { get; init; }
}

public sealed record HelpVersionedRequestDto
{
    public required string ExpectedVersion { get; init; }
    public required string IdempotencyKey { get; init; }
}

public sealed record HelpFeedbackRequestDto
{
    public required int Stars { get; init; }
    public string? Comment { get; init; }
    public required string IdempotencyKey { get; init; }
}

public sealed record AssignmentStatusRequestDto
{
    /// <summary>ON_THE_WAY or ARRIVED.</summary>
    public required string Status { get; init; }
    public required string ExpectedVersion { get; init; }
    public required string IdempotencyKey { get; init; }
}
