namespace Solo_Mate_backend.Services.HelpMe.Eligibility;

public sealed record HelpingModeChangeResult
{
    public bool IsAuthorized { get; init; }

    public bool RequiresPersistence { get; init; }

    public bool ResultingMode { get; init; }

    public bool MustWithdrawPendingOffers { get; init; }

    public bool MustSuppressNewOffers { get; init; }

    public bool MustSuppressNewOfferPushes { get; init; }

    public bool MustPreserveActiveAssignment { get; init; }

    public bool RequiresActiveAssignmentResolution { get; init; }

    public bool PreserveRequesterNotificationEligibility
    {
        get;
        init;
    }
}
