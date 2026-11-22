namespace Solo_Mate_backend.DTOs.Notifications;

public sealed class NotificationPreferenceDto
{
    public bool PushEnabled { get; init; }

    public bool ConnectMePush { get; init; }

    public bool ChatPush { get; init; }

    public bool HelpMePush { get; init; }

    public int Version { get; init; }
}