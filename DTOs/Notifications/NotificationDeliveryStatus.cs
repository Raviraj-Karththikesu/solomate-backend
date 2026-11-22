namespace Solo_Mate_backend.DTOs.Notifications;

public static class NotificationDeliveryStatus
{
    public const string Pending = "Pending";

    public const string RetryPending = "RetryPending";

    public const string Sending = "Sending";

    public const string ProviderAccepted =
        "ProviderAccepted";

    public const string FailedTransient =
        "FailedTransient";

    public const string UnknownOutcome =
        "UnknownOutcome";

    public const string Failed = "Failed";

    public const string Suppressed = "Suppressed";

    public const string Expired = "Expired";

    public static bool IsTerminal(string status)
    {
        return status is
            ProviderAccepted or
            FailedTransient or
            UnknownOutcome or
            Failed or
            Suppressed or
            Expired;
    }

    public static bool IsWaiting(string status)
    {
        return status is Pending or RetryPending;
    }
}