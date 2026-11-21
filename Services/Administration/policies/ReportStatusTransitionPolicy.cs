
namespace Solo_Mate_backend.Services.Administration.Policies;

public static class ReportStatusTransitionPolicy
{
    public const string Open = "Open";
    public const string Reviewing = "Reviewing";
    public const string Resolved = "Resolved";
    public const string Dismissed = "Dismissed";

    public static bool IsValidStatus(string? status)
    {
        return status is
            Open or Reviewing or Resolved or Dismissed;
    }

    public static bool IsFinalStatus(string? status)
    {
        return status is Resolved or Dismissed;
    }

    public static bool CanTransition(
        string? currentStatus,
        string? targetStatus)
    {
        if (!IsValidStatus(currentStatus) ||
            !IsValidStatus(targetStatus))
        {
            return false;
        }

        if (currentStatus == targetStatus)
        {
            return false;
        }

        return currentStatus switch
        {
            Open => targetStatus == Reviewing,

            Reviewing => targetStatus
                is Resolved or Dismissed,

            Resolved => false,

            Dismissed => false,

            _ => false
        };
    }

    public static bool CanApplyDecision(
        string? currentStatus,
        string? decision)
    {
        if (decision is not (Resolved or Dismissed))
        {
            return false;
        }

        return CanTransition(
            currentStatus,
            decision);
    }
}
