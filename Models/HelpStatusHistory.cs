using Solo_Mate_backend.Enums;

namespace Solo_Mate_backend.Models;

public class HelpStatusHistory
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid HelpRequestId { get; init; }

    public Guid? HelpAssignmentId { get; init; }

    public Guid? HelpOfferId { get; init; }

    public HelpRequestStatus? PreviousRequestStatus { get; init; }

    public HelpRequestStatus NewRequestStatus { get; init; }

    public AssignmentStatus? PreviousAssignmentStatus { get; init; }

    public AssignmentStatus? NewAssignmentStatus { get; init; }

    public Guid? ActorUserId { get; init; }

    public string ActionCode { get; init; } = string.Empty;

    public string? Reason { get; init; }

    public DateTimeOffset OccurredAt { get; init; }
}
