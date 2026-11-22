using Solo_Mate_backend.Services.HelpMe.Cancellation;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;
using Solo_Mate_backend.Services.HelpMe.Notifications;

namespace Solo_Mate_backend.Services.HelpMe.Transactions;

/// <summary>
/// Internal cancellation transaction plan.
///
/// This is not a database entity or public API DTO.
///
/// The persistence adapter must execute every required
/// operation atomically using the centralized schema.
/// </summary>
public sealed record HelpCancellationTransactionPlan
{
    public required Guid RequestId { get; init; }

    public Guid? AssignmentId { get; init; }

    public Guid? HelperUserId { get; init; }

    public required Guid ActorUserId { get; init; }

    public required HelpCancellationAction Action { get; init; }

    public string? Reason { get; init; }

    public required HelpRequestStatus PreviousRequestStatus
    {
        get;
        init;
    }

    public required HelpRequestStatus NewRequestStatus
    {
        get;
        init;
    }

    public AssignmentStatus? PreviousAssignmentStatus
    {
        get;
        init;
    }

    public AssignmentStatus? NewAssignmentStatus
    {
        get;
        init;
    }

    public required string RequestExpectedVersion
    {
        get;
        init;
    }

    public string? AssignmentExpectedVersion
    {
        get;
        init;
    }

    public required bool WithdrawPendingOffers
    {
        get;
        init;
    }

    public required bool StopLocationSharing
    {
        get;
        init;
    }

    public required bool ReleaseHelperAllocation
    {
        get;
        init;
    }

    public required bool AppendStatusHistory
    {
        get;
        init;
    }

    public required bool PersistIdempotencyResult
    {
        get;
        init;
    }

    public required IReadOnlyList<HelpNotificationEvent> OutboxEvents
    {
        get;
        init;
    }

    public required DateTimeOffset OccurredAt
    {
        get;
        init;
    }

    public bool AllowAutomaticReassignment => false;
}
