namespace Solo_Mate_backend.DTOs.Notifications;

public sealed class NotificationPage
{
    public IReadOnlyList<NotificationItemDto> Items
    {
        get;
        init;
    } = Array.Empty<NotificationItemDto>();

    public string? NextCursor { get; init; }

    // Separate signed account-bound snapshot token.
    public string? ReadAllBoundary { get; init; }

    public int UnreadCount { get; init; }
}