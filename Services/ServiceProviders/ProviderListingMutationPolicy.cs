namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Enforces approved provider listing draft policies.
/// Submission and publication remain fail-closed.
/// </summary>
internal static class ProviderListingMutationPolicy
{
    private static void RequireApprovedProvider(
        string? providerStatus)
    {
        if (providerStatus != "Approved")
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "An approved provider profile is required.");
        }
    }

    public static void RequireCreationAllowed(
        string? providerStatus)
    {
        RequireApprovedProvider(providerStatus);
    }

    public static void RequireUpdateAllowed(
        string? providerStatus,
        string? currentStatus,
        bool hasChanges)
    {
        RequireApprovedProvider(providerStatus);

        // No-op requests must satisfy the same eligibility
        // and lifecycle restrictions.
        if (currentStatus != "Draft")
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Only owned Draft listings can be edited.");
        }
    }

    public static void RequireSubmissionAllowed(
        string? currentStatus)
    {
        if (!ProviderWorkflowRules
                .CanSubmitListingFromStatus(currentStatus))
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "The current listing status does not allow submission.");
        }

        // Complete submission and publication lifecycle,
        // evidence and notification policies remain pending.
        throw new ProviderOperationException(
            ProviderOperationError.PolicyPending,
            "Listing submission eligibility awaits approval.");
    }
}
