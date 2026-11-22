namespace Solo_Mate_backend.DTOs.Notifications;

/// <summary>
/// Internal delivery attempt snapshot.
/// Does not expose the raw device token.
/// </summary>
public sealed class NotificationDeliveryDto
{
    public Guid DeliveryLogId { get; init; }

    public Guid NotificationId { get; init; }

    public Guid RecipientUserId { get; init; }

    public Guid? DeviceTokenId { get; init; }

    public Guid? SessionId { get; init; }

    public Guid? RegistrationGeneration { get; init; }

    public int AttemptNo { get; init; }

    public required string Status { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime UpdatedAt { get; init; }

    public DateTime? NextAttemptAt { get; init; }

    public DateTime? CompletedAt { get; init; }

    public Guid? LeaseOwner { get; init; }

    public DateTime? LeaseUntil { get; init; }

    public string? ProviderMessageId { get; init; }

    public string? ErrorCode { get; init; }
}