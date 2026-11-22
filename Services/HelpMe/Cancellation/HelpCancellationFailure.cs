namespace Solo_Mate_backend.Services.HelpMe.Cancellation;

public enum HelpCancellationFailure
{
    None = 0,
    UnauthorizedActor = 1,
    InvalidResourceRelationship = 2,
    InvalidRequestState = 3,
    InvalidAssignmentState = 4,
    InvalidCancellationAction = 5,
    OwnershipRequired = 6,
    AssignedHelperRequired = 7
}
