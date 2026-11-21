namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AdminAuditListQuery
{
    public Guid? ActorUserId { get; init; }

    public string? Action { get; init; }

    public string? TargetType { get; init; }

    public Guid? TargetId { get; init; }

    public DateTimeOffset? FromUtc { get; init; }

    public DateTimeOffset? ToUtc { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public string SortBy { get; init; } = "CreatedAt";

    public string SortDirection { get; init; } = "desc";
}