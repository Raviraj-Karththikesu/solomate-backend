namespace Solo_Mate_backend.Services.HelpMe.Eligibility;

public static class HelpingModePolicy
{
    public static HelpingModeChangeResult EvaluateChange(
        HelpingModeChangeContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var authorized =
            context.ActorUserId != Guid.Empty &&
            context.TargetUserId != Guid.Empty &&
            context.ActorUserId == context.TargetUserId &&
            context.IsAuthenticated &&
            context.IsTraveler &&
            context.IsAccountActive &&
            !context.IsRestricted;

        if (!authorized)
        {
            return new HelpingModeChangeResult
            {
                IsAuthorized = false
            };
        }

        var modeChanged =
            context.CurrentMode != context.RequestedMode;

        var disabling =
            !context.RequestedMode;

        return new HelpingModeChangeResult
        {
            IsAuthorized = true,

            RequiresPersistence = modeChanged,

            ResultingMode = context.RequestedMode,

            MustWithdrawPendingOffers =
                disabling &&
                context.HasPendingOffers,

            MustSuppressNewOffers = disabling,

            MustSuppressNewOfferPushes = disabling,

            MustPreserveActiveAssignment =
                context.HasActiveAssignment,

            RequiresActiveAssignmentResolution =
                disabling &&
                context.HasActiveAssignment,

            PreserveRequesterNotificationEligibility = true
        };
    }
}
