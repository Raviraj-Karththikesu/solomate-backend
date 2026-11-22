namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Defines approved source-state rules for provider
/// profile and listing submission.
/// These rules do not replace authorization,
/// eligibility or concurrency enforcement.
/// </summary>
public static class ProviderWorkflowRules
{
    public static bool CanSubmitProfileFromStatus(
        string? currentStatus)
    {
        return currentStatus is
            "Draft" or
            "ChangesRequested";
    }

    public static bool CanSubmitListingFromStatus(
        string? currentStatus)
    {
        return currentStatus is
            "Draft" or
            "ChangesRequested" or
            "Unpublished";
    }

    // Preserve the original contract for existing callers
    // and regression tests. New operations must use the
    // explicit profile or listing submission methods.
    public static bool CanSubmitFromStatus(
        string? currentStatus)
    {
        return CanSubmitProfileFromStatus(
            currentStatus);
    }
}
