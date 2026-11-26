using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Notifications.Policies;
using Solo_Mate_backend.Services.Notifications.Serialization;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Repositories.Notifications;

// Review candidate only. Stage metadata in the caller's transaction.
// Never save independently, commit, acquire an inbox lock or call a provider.
internal static class ConnectMeNotificationProducer
{
    internal static void StageRequested(AppDbContext db, ConnectionRequest request)
    {
        if (request.Status != "Pending" || request.RespondedAt.HasValue ||
            db.Entry(request).State != EntityState.Added)
            throw new InvalidOperationException("New pending request required.");

        Stage(db, NotificationEventTypes.ConnectionRequested,
            "ConnectionRequest", request.RequestId, request.RequestId,
            request.SenderId, request.RecipientId, request.CreatedAt,
            new NotificationEventDataDto { ConnectionRequestId = request.RequestId });
    }

    internal static void StageAccepted(AppDbContext db, ConnectionRequest request,
        Connection connection)
    {
        if (request.Status != "Accepted" || request.RespondedAt is null ||
            connection.Status != "Active" || connection.AcceptedRequestId != request.RequestId ||
            connection.CreatedAt != request.RespondedAt.Value ||
            db.Entry(connection).State != EntityState.Added ||
            !((connection.UserLowId == request.SenderId && connection.UserHighId == request.RecipientId) ||
              (connection.UserHighId == request.SenderId && connection.UserLowId == request.RecipientId)))
            throw new InvalidOperationException("New accepted connection required.");

        Stage(db, NotificationEventTypes.ConnectionAccepted,
            "Connection", connection.ConnectionId, request.RequestId,
            request.RecipientId, request.SenderId, request.RespondedAt.Value,
            new NotificationEventDataDto {
                ConnectionRequestId = request.RequestId, ConnectionId = connection.ConnectionId
            });
    }

    internal static void StageMessage(AppDbContext db, Connection connection, Message message)
    {
        if (connection.Status != "Active" || message.ConnectionId != connection.ConnectionId ||
            message.Sequence <= 0 || message.Sequence != connection.LastMessageSequence ||
            db.Entry(message).State != EntityState.Added ||
            connection.UserLowId == connection.UserHighId ||
            (message.SenderId != connection.UserLowId && message.SenderId != connection.UserHighId))
            throw new InvalidOperationException("New authorized conversation message required.");

        Guid recipient = message.SenderId == connection.UserLowId
            ? connection.UserHighId : connection.UserLowId;

        Stage(db, NotificationEventTypes.ChatMessageCreated,
            "Conversation", connection.ConnectionId, message.MessageId,
            message.SenderId, recipient, message.SentAt,
            new NotificationEventDataDto {
                ConversationId = connection.ConnectionId, MessageId = message.MessageId
            });
    }

    private static void Stage(AppDbContext db, string eventType, string aggregateType,
        Guid aggregateId, Guid logicalId, Guid actor, Guid recipient,
        DateTimeOffset occurred, NotificationEventDataDto data)
    {
        var transaction = db.Database.CurrentTransaction;
        if (transaction is null || transaction.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable ||
            System.Transactions.Transaction.Current is not null)
            throw new InvalidOperationException("Owned serializable producer transaction required.");

        if (logicalId == Guid.Empty || actor == Guid.Empty || recipient == Guid.Empty || actor == recipient ||
            occurred.Offset != TimeSpan.Zero || occurred > DateTimeOffset.UtcNow)
            throw new InvalidOperationException("Invalid trusted producer metadata.");

        // Stable, domain-separated key for each logical creation event.
        // Existing committed replay paths return BEFORE staging. A duplicate PK
        // fails the whole transaction; never swallow a conflicting event.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(
            $"SoloMate.ConnectMe.Outbox.v1|{eventType}|{logicalId:D}"));
        var eventId = new Guid(hash.AsSpan(0, 16));
        var item = new NotificationEventDto {
            EventId = eventId, SchemaVersion = 1, EventType = eventType,
            AggregateType = aggregateType, AggregateId = aggregateId,
            ActorUserId = actor, RecipientUserIds = new[] { recipient },
            OccurredAt = occurred.UtcDateTime,
            // Candidate lifetime follows the existing 24-hour policy ceiling.
            ExpiresAt = occurred.UtcDateTime.AddHours(24), Data = data
        };
        NotificationEventValidator.ValidateEvent(item);
        NotificationEventPolicy.ValidateMaximumPushLifetime(item);
        var now = DateTimeOffset.UtcNow;
        db.OutboxEvents.Add(new OutboxEvent {
            EventId = item.EventId, SchemaVersion = item.SchemaVersion,
            EventType = item.EventType, AggregateType = item.AggregateType,
            AggregateId = item.AggregateId, ActorUserId = item.ActorUserId,
            RecipientUserIdsJson = JsonSerializer.Serialize(item.RecipientUserIds),
            DataJson = NotificationEventJsonCodec.SerializeData(item),
            OccurredAt = new DateTimeOffset(item.OccurredAt),
            ExpiresAt = new DateTimeOffset(item.ExpiresAt),
            ProcessingStatus = "Pending", RetryCount = 0,
            NextAttemptAt = now, CreatedAt = now, UpdatedAt = now
        });
    }
}
