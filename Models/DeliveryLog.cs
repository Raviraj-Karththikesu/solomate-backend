namespace Solo_Mate_backend.Models;

public class DeliveryLog
{
    public Guid DeliveryLogId { get; init; } = Guid.NewGuid();

    public Guid NotificationId { get; init; }

    public Guid RecipientUserId { get; init; }

    public Guid? DeviceTokenId { get; init; }

    // Historical registration context must not be reassigned.
    public Guid? SessionFamilyId { get; init; }

    public Guid? RegistrationGeneration { get; init; }

    public int AttemptNo { get; init; } = 1;

    public string Status { get; set; } = "Pending";

    public DateTimeOffset CreatedAt { get; init; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset? NextAttemptAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public Guid? LeaseOwner { get; set; }

    public DateTimeOffset? LeaseUntil { get; set; }

    public string? ProviderMessageId { get; set; }

    public string? ErrorCode { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
