namespace Solo_Mate_backend.Services.HelpMe.Authorization;

public sealed class HelpAuthorizationResult
{
    internal HelpAuthorizationResult(
        HelpAuthorizationFailure failure)
    {
        Failure = failure;
    }

    public HelpAuthorizationFailure Failure { get; }

    public bool IsAuthorized =>
        Failure == HelpAuthorizationFailure.None;
}
