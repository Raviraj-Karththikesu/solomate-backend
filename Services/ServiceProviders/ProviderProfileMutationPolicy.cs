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
            ? new[]
            {
                "businessName",
                "description",
                "categoryId",
                "locationLabel",
                "contactEmail",
                "contactPhone"
            }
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

    /// <summary>
    /// Submission rules: the profile must be Draft or ChangesRequested, and a
    /// business description must be present so reviewers have something to assess.
    /// </summary>
    public static void RequireSubmissionAllowed(
        string currentStatus,
        string? description)
    {
        if (!ProviderWorkflowRules
                .CanSubmitProfileFromStatus(currentStatus))
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "The current profile status does not allow submission.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "A business description is required before submission.");
        }
    }
}
