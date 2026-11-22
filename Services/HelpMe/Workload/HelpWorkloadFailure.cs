namespace Solo_Mate_backend.Services.HelpMe.Workload;

public enum HelpWorkloadFailure
{
    None = 0,

    InvalidIdentity = 1,

    UnauthorizedActor = 2,

    InvalidWorkloadState = 3,

    ActiveRequestLimitReached = 4,

    ActiveAssignmentLimitReached = 5
}
