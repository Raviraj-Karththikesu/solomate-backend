namespace Solo_Mate_backend.Services.HelpMe.Lifecycle;

public static class HelpRequestLifecyclePolicy
{
    public static bool IsTerminal(HelpRequestStatus status)
    {
        return status is
            HelpRequestStatus.Completed or
            HelpRequestStatus.Cancelled or
            HelpRequestStatus.Unfulfilled or
            HelpRequestStatus.Expired;
    }

    public static bool CanTransition(
        HelpRequestStatus current,
        HelpRequestStatus next)
    {
        if (!Enum.IsDefined(current) ||
            !Enum.IsDefined(next))
        {
            return false;
        }

        if (current == next || IsTerminal(current))
        {
            return false;
        }

        return current switch
        {
            HelpRequestStatus.Searching =>
                next is HelpRequestStatus.WaitingAcceptance
                    or HelpRequestStatus.Unfulfilled
                    or HelpRequestStatus.Expired
                    or HelpRequestStatus.Cancelled,

            HelpRequestStatus.WaitingAcceptance =>
                next is HelpRequestStatus.Accepted
                    or HelpRequestStatus.Unfulfilled
                    or HelpRequestStatus.Expired
                    or HelpRequestStatus.Cancelled,

            HelpRequestStatus.Accepted =>
                next is HelpRequestStatus.OnTheWay,

            HelpRequestStatus.OnTheWay =>
                next is HelpRequestStatus.Arrived,

            HelpRequestStatus.Arrived =>
                next is HelpRequestStatus.Completed,

            _ => false
        };
    }

    public static bool RequiresCancellationApproval(
        HelpRequestStatus current)
    {
        return current is
            HelpRequestStatus.Accepted or
            HelpRequestStatus.OnTheWay or
            HelpRequestStatus.Arrived;
    }
}
