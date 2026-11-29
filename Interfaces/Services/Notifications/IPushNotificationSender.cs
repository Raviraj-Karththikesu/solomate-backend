namespace Solo_Mate_backend.Interfaces.Services.Notifications;

/// <summary>Minimal push payload: generic text and an opaque NotificationId only (Task 07 section 11).</summary>
public sealed record PushMessage(Guid NotificationId, string Category, string Summary);

/// <summary>Provider outcome. ErrorCode uses the codes NotificationRetryPolicy understands.</summary>
public sealed record PushSendResult(bool Accepted, string? ProviderMessageId, string? ErrorCode,
    DateTime? RetryAfterUtc = null, bool ConfirmedInvalidToken = false)
{
    public static PushSendResult Success(string providerMessageId) => new(true, providerMessageId, null);
    public static PushSendResult Failure(string errorCode, DateTime? retryAfterUtc = null, bool confirmedInvalidToken = false) =>
        new(false, null, errorCode, retryAfterUtc, confirmedInvalidToken);
}

/// <summary>
/// External push transport (proposed: FCM HTTP v1). Provider acceptance is not proof
/// of device delivery. Implementations must never log tokens or payload content.
/// </summary>
public interface IPushNotificationSender
{
    bool IsConfigured { get; }

    Task<PushSendResult> SendAsync(string deviceToken, PushMessage message, CancellationToken cancellationToken);
}
