namespace Solo_Mate_backend.Services.HelpMe.Lifecycle;

public static class AssignmentLifecyclePolicy
{
    public static bool IsTerminal(AssignmentStatus status)
    {
        return status is
            AssignmentStatus.Completed or
            AssignmentStatus.Cancelled;
    }

    public static bool CanTransition(
        AssignmentStatus current,
        AssignmentStatus next)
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
            AssignmentStatus.Assigned =>
                next == AssignmentStatus.OnTheWay,

            AssignmentStatus.OnTheWay =>
                next == AssignmentStatus.Arrived,

            AssignmentStatus.Arrived =>
                next == AssignmentStatus.Completed,

            _ => false
        };
    }

    public static bool RequiresCancellationApproval(
        AssignmentStatus current)
    {
        return current is
            AssignmentStatus.Assigned or
            AssignmentStatus.OnTheWay or
            AssignmentStatus.Arrived;
    }
}
