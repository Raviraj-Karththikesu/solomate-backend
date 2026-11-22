using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Contracts;

// Logical application snapshots, not EF Core entities.

public sealed record HelpRequestSnapshot
{
    public required Guid RequestId { get; init; }

    public required Guid RequesterUserId { get; init; }

    public required string CategoryCode { get; init; }

    public required HelpRequestStatus Status { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? ExpiresAt { get; init; }

    public required string Version { get; init; }
}

public sealed record HelpOfferSnapshot
{
    public required Guid OfferId { get; init; }

    public required Guid RequestId { get; init; }

    public required Guid HelperUserId { get; init; }

    public required HelpOfferStatus Status { get; init; }

    public required DateTimeOffset ExpiresAt { get; init; }

    public required string Version { get; init; }
}

public sealed record HelpAssignmentSnapshot
{
    public required Guid AssignmentId { get; init; }

    public required Guid RequestId { get; init; }

    public required Guid OfferId { get; init; }

    public required Guid HelperUserId { get; init; }

    public required AssignmentStatus Status { get; init; }

    public required string Version { get; init; }
}

public sealed record HelperAvailabilitySnapshot
{
    public required Guid UserId { get; init; }

    public required bool HelpingModeEnabled { get; init; }

    public required bool IsAvailable { get; init; }

    public DateTimeOffset? LastAvailabilityAt { get; init; }

    public required string Version { get; init; }
}

public sealed record HelpStatusTransition
{
    public required Guid RequestId { get; init; }

    public Guid? ActorUserId { get; init; }

    public HelpRequestStatus? FromStatus { get; init; }

    public required HelpRequestStatus ToStatus { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }
}

public sealed record HelpFeedbackSnapshot
{
    public required Guid FeedbackId { get; init; }

    public required Guid RequestId { get; init; }

    public required Guid RaterUserId { get; init; }

    public required Guid HelperUserId { get; init; }

    public required int Stars { get; init; }

    public string? Comment { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
