namespace Solo_Mate_backend.Services.HelpMe.Workload;

public sealed record HelpWorkloadDecision(
    HelpWorkloadFailure Failure)
{
    public bool IsAllowed =>
        Failure == HelpWorkloadFailure.None;
}
