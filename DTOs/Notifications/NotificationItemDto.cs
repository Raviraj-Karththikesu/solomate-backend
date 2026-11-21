namespace Solo_Mate_backend.DTOs.Notifications;

public sealed class NotificationItemDto
{
    public Guid Id { get; init; }

    public required string Category { get; init; }

    public required string Summary { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? ReadAt { get; init; }
}