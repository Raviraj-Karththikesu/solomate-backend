namespace Solo_Mate_backend.DTOs.Notifications;

/// <summary>
/// Internal validated snapshot boundary.
/// Public APIs use an opaque signed boundary token.
/// </summary>
public sealed class NotificationReadBoundaryDto
{
    public Guid UserId { get; init; }

    public DateTime BoundaryCreatedAt { get; init; }

    public Guid BoundaryNotificationId { get; init; }

    public DateTime IssuedAt { get; init; }

    public DateTime ExpiresAt { get; init; }
}