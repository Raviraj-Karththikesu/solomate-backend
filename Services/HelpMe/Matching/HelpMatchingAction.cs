namespace Solo_Mate_backend.Services.HelpMe.Matching;

public enum HelpMatchingAction
{
    InvalidState = 0,

    StartRound = 1,

    WaitForCurrentRound = 2,

    MarkUnfulfilled = 3,

    MarkExpired = 4,

    StopMatching = 5
}
