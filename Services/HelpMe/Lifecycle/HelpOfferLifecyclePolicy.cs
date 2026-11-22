namespace Solo_Mate_backend.Services.HelpMe.Lifecycle;

public static class HelpOfferLifecyclePolicy
{
    public static bool IsTerminal(HelpOfferStatus status)
    {
        return status is
            HelpOfferStatus.Accepted or
            HelpOfferStatus.Declined or
            HelpOfferStatus.Expired or
            HelpOfferStatus.Withdrawn;
    }

    public static bool CanTransition(
        HelpOfferStatus current,
        HelpOfferStatus next)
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

        return current == HelpOfferStatus.Pending &&
            next is
                HelpOfferStatus.Accepted or
                HelpOfferStatus.Declined or
                HelpOfferStatus.Expired or
                HelpOfferStatus.Withdrawn;
    }

    public static bool CanAccept(
        HelpOfferStatus current,
        DateTimeOffset expiresAt,
        DateTimeOffset now)
    {
        return CanTransition(
                   current,
                   HelpOfferStatus.Accepted) &&
               now < expiresAt;
    }
}
