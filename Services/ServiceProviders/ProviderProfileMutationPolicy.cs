namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Enforces approved provider profile update policies.
/// Submission remains gated pending document approval.
/// </summary>
internal static class ProviderProfileMutationPolicy
{
    public static bool CanUpdateFromStatus(string? currentStatus)
    {
        return currentStatus is
            "Draft" or "ChangesRequested";
    }

    public static string[] GetAllowedEditFields(
        string? currentStatus)
    {
        return CanUpdateFromStatus(currentStatus)
            ? new[] { "businessName", "description" }
            : Array.Empty<string>();
    }

    public static void RequireUpdateAllowed(
        string currentStatus,
        bool hasChanges)
    {
        if (!CanUpdateFromStatus(currentStatus))
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Only Draft and ChangesRequested profiles can be edited.");
        }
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

        throw new ProviderOperationException(
            ProviderOperationError.PolicyPending,
            "Profile submission eligibility requirements await approval.");
    }
}
