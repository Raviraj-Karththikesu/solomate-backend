namespace Solo_Mate_backend.DTOs.Notifications;

public sealed class DeviceRegistrationResponse
{
    public Guid DeviceTokenId { get; init; }

    public bool Active { get; init; }
}