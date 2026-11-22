namespace Solo_Mate_backend.DTOs.Notifications;

/// <summary>
/// Internal target reference.
/// A target identifier alone does not grant access.
/// </summary>
public sealed class NotificationTargetDto
{
    public Guid NotificationId { get; init; }

    public Guid RecipientUserId { get; init; }

    public required string EventType { get; init; }

    public required string TargetType { get; init; }

    public Guid TargetId { get; init; }

    public DateTime ExpiresAt { get; init; }
}