using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Closure;

/// <summary>
/// Trusted server-side state used to determine
/// closure-related obligations.
///
/// This context must not be populated directly
/// from client input.
///
/// This policy does not authorize a state transition.
/// </summary>
public sealed record HelpClosureContext
{
    public required Guid RequestId { get; init; }

    public required HelpRequestStatus RequestStatus
    {
        get;
        init;
    }

    public Guid? AssignmentId { get; init; }

    public AssignmentStatus? CurrentAssignmentStatus
    {
        get;
        init;
    }

    public required bool IsLocationSharingActive
    {
        get;
        init;
    }

    public required bool HasLocationOwnerConsent
    {
        get;
        init;
    }

    public required bool HelpingModeEnabled
    {
        get;
        init;
    }
}
