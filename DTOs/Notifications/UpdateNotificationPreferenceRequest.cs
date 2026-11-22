using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Solo_Mate_backend.DTOs.Notifications;

public sealed class UpdateNotificationPreferenceRequest
{
    [JsonRequired]
    public bool PushEnabled { get; init; }

    [JsonRequired]
    public bool ConnectMePush { get; init; }

    [JsonRequired]
    public bool ChatPush { get; init; }

    [JsonRequired]
    public bool HelpMePush { get; init; }

    [JsonRequired]
    [Range(0, int.MaxValue)]
    public int Version { get; init; }
}