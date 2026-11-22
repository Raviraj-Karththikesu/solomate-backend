using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Notifications;

public sealed class NotificationQuery
{
    public string Filter { get; init; } = "all";

    public string? Cursor { get; init; }

    [Range(1, 50)]
    public int Limit { get; init; } = 20;
}