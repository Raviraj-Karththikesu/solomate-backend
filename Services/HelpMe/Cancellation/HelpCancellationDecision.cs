using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Cancellation;

public sealed record HelpCancellationDecision
{
    public required HelpCancellationFailure Failure
    {
        get;
        init;
    }

    public bool IsAllowed =>
        Failure == HelpCancellationFailure.None;

    public HelpRequestStatus? NewRequestStatus
    {
        get;
        init;
    }

    public AssignmentStatus? NewAssignmentStatus
    {
        get;
        init;
    }

    public bool MustWithdrawPendingOffers
    {
        get;
        init;
    }

    public bool MustStopLocationSharing
    {
        get;
        init;
    }

    public bool MustReleaseHelperAllocation
    {
        get;
        init;
    }

    public bool MustRecordHistory
    {
        get;
        init;
    }

    public bool MustGenerateNotificationEvents
    {
        get;
        init;
    }

    public bool MustPersistIdempotencyResult
    {
        get;
        init;
    }

    public bool CanAutomaticallyReassign => false;
}
