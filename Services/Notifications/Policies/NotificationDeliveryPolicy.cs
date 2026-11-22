using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public sealed class NotificationDeliveryPolicy
{
    private readonly INotificationDeliveryRepository
        _repository;

    public NotificationDeliveryPolicy(
        INotificationDeliveryRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));
    }

    /// <summary>
    /// Advisory pre-dispatch validation.
    /// Repository must recheck all current state.
    /// Not a guarantee against future account changes.
    /// </summary>
    public async Task<bool> CanDispatchAsync(
        NotificationDeliveryDto attempt,
        NotificationTargetDto target,
        Guid leaseOwner,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(target);

        NotificationValidator.ValidateId(
            attempt.DeliveryLogId,
            "DeliveryLogId");

        NotificationValidator.ValidateId(
            attempt.RecipientUserId,
            "RecipientUserId");

        NotificationValidator.ValidateId(
            leaseOwner,
            nameof(leaseOwner));

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        NotificationValidator.ValidateUtc(
            target.ExpiresAt,
            "ExpiresAt");

        if (attempt.AttemptNo < 1 ||
            attempt.AttemptNo >
                NotificationRetryPolicy.MaximumAttempts)
        {
            throw new ValidationException(
                "Invalid delivery attempt number.");
        }

        if (attempt.NotificationId == Guid.Empty ||
            attempt.NotificationId != target.NotificationId ||
            attempt.RecipientUserId != target.RecipientUserId ||
            target.TargetId == Guid.Empty)
        {
            return false;
        }

        if (utcNow >= target.ExpiresAt)
        {
            return false;
        }

        if (!attempt.DeviceTokenId.HasValue ||
            attempt.DeviceTokenId.Value == Guid.Empty ||
            !attempt.SessionId.HasValue ||
            attempt.SessionId.Value == Guid.Empty ||
            !attempt.RegistrationGeneration.HasValue ||
            attempt.RegistrationGeneration.Value == Guid.Empty)
        {
            return false;
        }

        if (!NotificationLeasePolicy.HasLiveClaim(
            attempt, leaseOwner, utcNow))
        {
            return false;
        }

        if (target.EventType ==
            NotificationEventTypes.HelpRequestAvailable)
        {
            return false;
        }

        return await _repository.CanSendAttemptAsync(
            attempt.DeliveryLogId,
            leaseOwner,
            utcNow,
            cancellationToken);
    }
}