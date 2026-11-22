using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Matching;

/// <summary>
/// Trusted server-side matching state.
/// Not a client request DTO or an EF Core entity.
/// </summary>
public sealed record HelpMatchingContext
{
    public required Guid RequestId { get; init; }

    public required HelpRequestStatus RequestStatus { get; init; }

    public required DateTimeOffset RequestCreatedAt { get; init; }

    public DateTimeOffset? RequestExpiresAt { get; init; }

    public required int CurrentRound { get; init; }

    public required bool HasActiveAssignment { get; init; }

    public required bool IsCurrentRoundCompleted { get; init; }

    public required bool HasPendingValidOffers { get; init; }
}
