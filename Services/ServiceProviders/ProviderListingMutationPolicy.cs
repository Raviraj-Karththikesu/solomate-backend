namespace Solo_Mate_backend.Services.ServiceProviders;
/// <summary>
/// Fail-closed listing mutation policy.
/// Unapproved eligibility, edit, evidence and notification
/// policies must not be bypassed.
/// </summary>
internal static class ProviderListingMutationPolicy
{
    public static void RequireCreationAllowed()
    {
        throw new ProviderOperationException(
            ProviderOperationError.PolicyPending,
            "Listing draft creation eligibility awaits approval.");
    }
    public static void RequireUpdateAllowed(
        string currentStatus,
        bool hasChanges)
    {
        if (currentStatus == "PendingReview")
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "A listing pending review cannot be edited.");
        }
        if (currentStatus == "Archived")
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "An archived listing cannot be edited.");
        }
        if (currentStatus == "Published" && hasChanges)
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Published listing changes require an approved unpublication workflow.");
        }
        throw new ProviderOperationException(
            ProviderOperationError.PolicyPending,
            hasChanges
                ? "Listing field edit permissions await approval."
                : "Listing update eligibility awaits approval.");
    }
    public static void RequireSubmissionAllowed(
        string currentStatus)
    {
        if (!ProviderWorkflowRules
                .CanSubmitListingFromStatus(currentStatus))
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "The current listing status does not allow submission.");
        }
        throw new ProviderOperationException(
            ProviderOperationError.PolicyPending,
            "Listing submission eligibility awaits approval.");
    }
}
