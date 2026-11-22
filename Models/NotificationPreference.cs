namespace Solo_Mate_backend.Models;

public class NotificationPreference
{
    public Guid UserId { get; set; }

    public bool PushEnabled { get; set; }

    public bool ConnectMePush { get; set; }

    public bool ChatPush { get; set; }

    public bool HelpMePush { get; set; }

    // Application-managed optimistic concurrency token.
    public int Version { get; set; } = 1;

    public DateTimeOffset UpdatedAt { get; set; }
        = DateTimeOffset.UtcNow;
}
