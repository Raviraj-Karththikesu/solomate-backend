namespace Solo_Mate_backend.DTOs.Notifications;

/// <summary>
/// Server-derived account and device registration snapshot.
/// Never accepted directly from an external client.
/// </summary>
public sealed class DeviceRegistrationContextDto
{
    public Guid DeviceTokenId { get; init; }

    public Guid UserId { get; init; }

    public Guid SessionId { get; init; }

    public Guid RegistrationGeneration { get; init; }

    public required string InstallationId { get; init; }

    public required string Platform { get; init; }

    public bool IsActive { get; init; }

    public DateTime LastSeenAt { get; init; }

    public DateTime UpdatedAt { get; init; }
}