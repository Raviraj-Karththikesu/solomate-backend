namespace Solo_Mate_backend.Services.HelpMe.Eligibility;

public sealed record HelpingModeChangeContext
{
    public required Guid ActorUserId { get; init; }

    public required Guid TargetUserId { get; init; }

    public required bool IsAuthenticated { get; init; }

    public required bool IsTraveler { get; init; }

    public required bool IsAccountActive { get; init; }

    public required bool IsRestricted { get; init; }

    public required bool CurrentMode { get; init; }

    public required bool RequestedMode { get; init; }

    public required bool HasPendingOffers { get; init; }

    public required bool HasActiveAssignment { get; init; }
}
