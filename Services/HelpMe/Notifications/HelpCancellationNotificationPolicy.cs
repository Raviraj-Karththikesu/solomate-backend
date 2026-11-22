using Solo_Mate_backend.Services.HelpMe.Cancellation;
using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Notifications;

public static class HelpCancellationNotificationPolicy
{
    public static IReadOnlyList<HelpNotificationEvent> CreateEvents(
        HelpCancellationContext context,
        IEnumerable<HelpOfferSnapshot> pendingOffers,
        DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(context);

        ArgumentNullException.ThrowIfNull(pendingOffers);

        if (occurredAt == default)
        {
            throw new ArgumentOutOfRangeException(
                nameof(occurredAt));
        }

        if (!HelpCancellationTransitionPolicy.CanCancel(
                context))
        {
            return Array.Empty<HelpNotificationEvent>();
        }

        var recipients = new HashSet<Guid>();

        var request = context.Request;

        var actorId = context.Actor.UserId;

        var assignment = context.Assignment;

        if (assignment is not null)
        {
            if (context.Action ==
                HelpCancellationAction.RequesterCancellation)
            {
                recipients.Add(assignment.HelperUserId);
            }
            else
            {
                recipients.Add(request.RequesterUserId);
            }
        }

        // Offers must be obtained from trusted
        // repository queries for this request.

        foreach (var offer in pendingOffers)
        {
            if (offer is null ||
                offer.OfferId == Guid.Empty ||
                offer.RequestId != request.RequestId ||
                offer.HelperUserId == Guid.Empty ||
                offer.HelperUserId ==
                    request.RequesterUserId ||
                offer.Status != HelpOfferStatus.Pending)
            {
                throw new InvalidOperationException(
                    "Invalid pending offer relationship.");
            }

            if (offer.ExpiresAt > occurredAt)
            {
                recipients.Add(offer.HelperUserId);
            }
        }

        // Never send a cancellation notification
        // back to the actor who initiated it.

        recipients.Remove(actorId);

        var events = new List<HelpNotificationEvent>();

        foreach (var recipientId in recipients.OrderBy(id => id))
        {
            events.Add(
                HelpNotificationEventFactory.RequestCancelled(
                    request.RequestId,
                    assignment?.AssignmentId,
                    actorId,
                    recipientId,
                    occurredAt));
        }

        return events.AsReadOnly();
    }
}
