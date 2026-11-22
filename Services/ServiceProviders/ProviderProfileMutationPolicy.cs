namespace Solo_Mate_backend.Services.ServiceProviders;
/// <summary>
/// Fail-closed boundary for provider profile mutation policies.
///
/// Field-level edit permissions and submission evidence
/// requirements must receive centralized approval before
/// mutations can be enabled.
/// </summary>
internal static class ProviderProfileMutationPolicy
{
    public static void RequireUpdateAllowed(
        string currentStatus,
        bool hasChanges)
    {
        if (currentStatus == "PendingReview")
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "A profile pending review cannot be edited.");
        }
        // Do not grant edit permissions based solely
        // on the profile submission lifecycle.
        //
        // No-op requests must also pass the final
        // approved lifecycle and eligibility policies.
        throw new ProviderOperationException(
            ProviderOperationError.PolicyPending,
            hasChanges
                ? "Profile field edit permissions await approval."
                : "Profile update eligibility policy awaits approval.");
    }
    public static void RequireSubmissionAllowed(
        string currentStatus)
    {
        if (!ProviderWorkflowRules
                .CanSubmitProfileFromStatus(currentStatus))
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "The current profile status does not allow submission.");
        }
        // The lifecycle transition is defined.
        // Required document evidence and applicable
        // notification obligations are not yet finalized.
        //
        // Do not treat missing evidence rules as
        // permission to submit without evidence.
        throw new ProviderOperationException(
            ProviderOperationError.PolicyPending,
            "Profile submission eligibility requirements await approval.");
    }
}
