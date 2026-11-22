namespace Solo_Mate_backend.Services.ServiceProviders;

public static class ProviderWorkflowRules
{
    public static bool CanSubmitFromStatus(string? currentStatus)
    {
        return currentStatus is "Draft"
            or "ChangesRequested";
    }
}
