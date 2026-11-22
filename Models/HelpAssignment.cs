using Solo_Mate_backend.Enums;

namespace Solo_Mate_backend.Models;

public class HelpAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid HelpRequestId { get; set; }

    public Guid HelpOfferId { get; set; }

    public Guid HelperUserId { get; set; }

    public AssignmentStatus Status { get; set; }
        = AssignmentStatus.Assigned;

    public DateTimeOffset AssignedAt { get; set; }

    public DateTimeOffset? OnTheWayAt { get; set; }

    public DateTimeOffset? ArrivedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
