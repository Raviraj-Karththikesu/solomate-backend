namespace Solo_Mate_backend.Services.HelpMe.Lifecycle;

public enum HelpRequestStatus
{
    Searching = 1,
    WaitingAcceptance = 2,
    Accepted = 3,
    OnTheWay = 4,
    Arrived = 5,
    Completed = 6,
    Cancelled = 7,
    Unfulfilled = 8,
    Expired = 9
}
