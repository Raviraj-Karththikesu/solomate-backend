namespace Solo_Mate_backend.DTOs.HelpMe.Requests;

/// <summary>
/// Request submitted by the assigned helper to withdraw
/// from an active assistance relationship.
/// </summary>
public sealed record WithdrawHelpAssignmentRequestDto
{
    public required Guid AssignmentId { get; init; }

    public string? Reason { get; init; }

    public required string ExpectedVersion { get; init; }

    public required string IdempotencyKey { get; init; }
}
