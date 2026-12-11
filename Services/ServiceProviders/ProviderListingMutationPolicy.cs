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
        if (currentStatus is not ("Draft" or "ChangesRequested" or "Unpublished"))
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Only listings that are a draft, need changes or are unpublished can be edited.");
        }
    }

    /// <summary>
    /// Photos stay editable after submission and publishing (a published listing goes back
    /// to review when one is added); rejected and suspended listings stay closed.
    /// </summary>
    public static void RequireMediaChangeAllowed(
        string? providerStatus,
        string? currentStatus)
    {
        RequireApprovedProvider(providerStatus);

        if (currentStatus is not ("Draft" or "PendingReview" or "Published"
            or "ChangesRequested" or "Unpublished"))
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Photos cannot be changed in the current listing status.");
        }
    }

    /// <summary>
    /// Submission rules: Draft, ChangesRequested or Unpublished listings of an approved
    /// provider, with a description and a place so reviewers and travelers have the basics.
    /// </summary>
    public static void RequireSubmissionAllowed(
        string? currentStatus,
        string? description,
        string? locationLabel)
    {
        if (!ProviderWorkflowRules
                .CanSubmitListingFromStatus(currentStatus))
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "The current listing status does not allow submission.");
        }

        if (string.IsNullOrWhiteSpace(description) ||
            string.IsNullOrWhiteSpace(locationLabel))
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "A description and a location are required before submission.");
        }
    }
}
