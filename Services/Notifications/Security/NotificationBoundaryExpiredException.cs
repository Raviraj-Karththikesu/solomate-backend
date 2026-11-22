namespace Solo_Mate_backend.Services.Notifications.Security;

/// <summary>
/// Runtime API integration must map this to
/// HTTP 409 with code BOUNDARY_EXPIRED.
/// </summary>
public sealed class NotificationBoundaryExpiredException
    : Exception
{
    public const string ErrorCode = "BOUNDARY_EXPIRED";

    public NotificationBoundaryExpiredException()
        : base("Refresh notifications and try again.")
    {
    }
}