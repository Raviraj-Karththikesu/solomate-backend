namespace Solo_Mate_backend.Services.HelpMe.Closure;

public sealed record HelpClosureDecision
{
    public required bool IsValidState { get; init; }

    public bool MustStopLocationSharing { get; init; }

    public bool MustReleaseHelperAllocation { get; init; }

    public bool MustWithdrawPendingOffers { get; init; }

    public bool MustPreserveActiveAssignment { get; init; }

    public bool MustSuppressNewOffers { get; init; }

    public bool PreserveRequesterNotificationEligibility =>
        true;

    public bool CanAutomaticallyReassign => false;

    public string? FailureCode { get; init; }
}
