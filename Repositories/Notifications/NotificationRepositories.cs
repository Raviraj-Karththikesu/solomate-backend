using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.Authentication;
using Solo_Mate_backend.Services.Notifications.Policies;
using Solo_Mate_backend.Services.Notifications.Security;
using Solo_Mate_backend.Services.Notifications.Serialization;

namespace Solo_Mate_backend.Repositories.Notifications;

internal static class NotificationTime
{
    public static DateTime Utc(DateTimeOffset value) => value.UtcDateTime;
    public static DateTimeOffset Offset(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? new DateTimeOffset(value, TimeSpan.Zero)
            : throw new ValidationException("UTC timestamp required.");

    // Internal positional cursor (service layer signs/verifies the public token).
    public static string Position(DateTimeOffset createdAt, Guid id) =>
        createdAt.UtcTicks.ToString(CultureInfo.InvariantCulture) + ":" + id.ToString("N");

    public static (DateTimeOffset CreatedAt, Guid Id) ParsePosition(string value)
    {
        var parts = value.Split(':');
        if (parts.Length != 2 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
            !Guid.TryParseExact(parts[1], "N", out var id))
            throw new ValidationException("Invalid notification cursor.");
        return (new DateTimeOffset(ticks, TimeSpan.Zero), id);
    }
}

internal static class NotificationSessions
{
    /// <summary>
    /// Active registrations whose session family is still bearer-eligible. Inlines the exact
    /// predicate of RefreshSessionRepository.EligibleSessions (which EF cannot compose with a
    /// correlated session id): active, verified traveler; unrevoked, unreplaced, unexpired session.
    /// </summary>
    public static IQueryable<DeviceToken> ActiveDevices(AppDbContext db, DateTime utcNow) =>
        db.DeviceTokens.Where(t => t.IsActive &&
            db.Users.Any(u => u.UserId == t.UserId && u.IsActive && u.IsEmailVerified && u.Role == UserRole.Traveler) &&
            db.RefreshSessions.Any(s => s.UserId == t.UserId && s.TokenFamilyId == t.SessionFamilyId && s.RevokedAt == null &&
                                        s.ReplacedBySessionId == null && s.ExpiresAt > utcNow));
}

public sealed class NotificationAccountRepository(AppDbContext db, TimeProvider clock) : INotificationAccountRepository
{
    public Task<bool> IsActiveTravelerAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking().AnyAsync(u => u.UserId == userId && u.IsActive && u.IsEmailVerified &&
            u.Role == UserRole.Traveler &&
            !db.AccountRestrictions.Any(r => r.UserId == userId && r.EndedAt == null), cancellationToken);

    // Same session rule the JWT bearer pipeline applies (sid = refresh token family).
    public Task<bool> IsActiveSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default) =>
        RefreshSessionRepository.EligibleSessions(db.Users.AsNoTracking(), db.RefreshSessions.AsNoTracking(),
            userId, sessionId, UserRole.Traveler, clock.GetUtcNow().UtcDateTime).AnyAsync(cancellationToken);
}

public sealed class NotificationPreferenceRepository(AppDbContext db, TimeProvider clock) : INotificationPreferenceRepository
{
    public Task<NotificationPreferenceDto?> GetAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.NotificationPreferences.AsNoTracking().Where(p => p.UserId == userId).Select(p => new NotificationPreferenceDto
        {
            PushEnabled = p.PushEnabled, ConnectMePush = p.ConnectMePush, ChatPush = p.ChatPush,
            HelpMePush = p.HelpMePush, Version = p.Version
        }).SingleOrDefaultAsync(cancellationToken);

    public async Task<NotificationPreferenceDto?> TryUpdateAsync(Guid userId, UpdateNotificationPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.GetUtcNow();
        if (request.Version == 0)
        {
            // Version 0 = "no saved preferences yet": first save creates Version 1.
            if (await db.NotificationPreferences.AnyAsync(p => p.UserId == userId, cancellationToken)) return null;
            db.NotificationPreferences.Add(new NotificationPreference
            {
                UserId = userId, PushEnabled = request.PushEnabled, ConnectMePush = request.ConnectMePush,
                ChatPush = request.ChatPush, HelpMePush = request.HelpMePush, Version = 1, UpdatedAt = now
            });
            try { await db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateException) { db.ChangeTracker.Clear(); return null; }
            return await GetAsync(userId, cancellationToken);
        }

        var rows = await db.NotificationPreferences.Where(p => p.UserId == userId && p.Version == request.Version)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.PushEnabled, request.PushEnabled)
                .SetProperty(p => p.ConnectMePush, request.ConnectMePush).SetProperty(p => p.ChatPush, request.ChatPush)
                .SetProperty(p => p.HelpMePush, request.HelpMePush).SetProperty(p => p.Version, p => p.Version + 1)
                .SetProperty(p => p.UpdatedAt, now), cancellationToken);
        return rows == 1 ? await GetAsync(userId, cancellationToken) : null;
    }
}

public sealed class NotificationRepository(AppDbContext db, TimeProvider clock) : INotificationRepository
{
    public async Task<NotificationPage> GetPageAsync(Guid userId, NotificationQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var owned = db.Notifications.AsNoTracking().Where(n => n.RecipientUserId == userId);
        var page = query.Filter == "unread" ? owned.Where(n => n.ReadAt == null) : owned;
        if (!string.IsNullOrEmpty(query.Cursor))
        {
            // CreatedAt is strictly increasing per recipient, so a timestamp bound is exact.
            var (createdAt, _) = NotificationTime.ParsePosition(query.Cursor);
            page = page.Where(n => n.CreatedAt < createdAt);
        }

        var rows = await page.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.NotificationId)
            .Take(query.Limit + 1).ToListAsync(cancellationToken);
        var items = rows.Take(query.Limit).ToList();
        var newest = await owned.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.NotificationId)
            .Select(n => new { n.CreatedAt, n.NotificationId }).FirstOrDefaultAsync(cancellationToken);

        return new NotificationPage
        {
            Items = items.Select(n => new NotificationItemDto
            {
                Id = n.NotificationId, Category = n.Category, Summary = n.Summary,
                CreatedAt = n.CreatedAt.UtcDateTime, ReadAt = n.ReadAt?.UtcDateTime
            }).ToList(),
            NextCursor = rows.Count > query.Limit ? NotificationTime.Position(items[^1].CreatedAt, items[^1].NotificationId) : null,
            ReadAllBoundary = newest is null ? null : NotificationTime.Position(newest.CreatedAt, newest.NotificationId),
            UnreadCount = await owned.CountAsync(n => n.ReadAt == null, cancellationToken)
        };
    }

    public Task<NotificationTargetDto?> GetOwnedTargetAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default) =>
        (from n in db.Notifications.AsNoTracking()
         join e in db.OutboxEvents.AsNoTracking() on n.EventId equals e.EventId
         where n.NotificationId == notificationId && n.RecipientUserId == userId
         select new NotificationTargetDto
         {
             NotificationId = n.NotificationId, RecipientUserId = n.RecipientUserId, EventType = e.EventType,
             TargetType = n.TargetType, TargetId = n.TargetId, ExpiresAt = n.ExpiresAt.UtcDateTime
         }).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> ExistsForRecipientAsync(Guid eventId, Guid recipientUserId, CancellationToken cancellationToken = default) =>
        db.Notifications.AnyAsync(n => n.EventId == eventId && n.RecipientUserId == recipientUserId, cancellationToken);

    public Task<int> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Notifications.CountAsync(n => n.RecipientUserId == userId && n.ReadAt == null, cancellationToken);

    public async Task<bool> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        // Preserve an existing ReadAt; never before CreatedAt (CK_Notifications_ReadAt).
        await db.Notifications.Where(n => n.NotificationId == notificationId && n.RecipientUserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, n => n.CreatedAt > now ? n.CreatedAt : now), cancellationToken);
        return await db.Notifications.AnyAsync(n => n.NotificationId == notificationId && n.RecipientUserId == userId, cancellationToken);
    }

    public async Task MarkAllReadAsync(Guid userId, NotificationReadBoundaryDto boundary, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(boundary);
        var now = clock.GetUtcNow();
        var limit = NotificationTime.Offset(boundary.BoundaryCreatedAt);
        await db.Notifications.Where(n => n.RecipientUserId == userId && n.ReadAt == null && n.CreatedAt <= limit)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, n => n.CreatedAt > now ? n.CreatedAt : now), cancellationToken);
    }
}

public sealed class NotificationTargetRepository(AppDbContext db, TimeProvider clock) : INotificationTargetRepository
{
    private Task<bool> Blocked(Guid a, Guid b, CancellationToken ct) =>
        db.Blocks.AnyAsync(x => (x.BlockerId == a && x.BlockedId == b) || (x.BlockerId == b && x.BlockedId == a), ct);

    public async Task<bool> ValidateEventRelationshipsAsync(NotificationEventDto e, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(e);
        var d = e.Data;
        switch (e.AggregateType)
        {
            case "ConnectionRequest":
                return d.ConnectionRequestId == e.AggregateId &&
                       await db.ConnectionRequests.AnyAsync(r => r.RequestId == e.AggregateId && r.SenderId == e.ActorUserId, cancellationToken);
            case "Connection":
                return d.ConnectionId == e.AggregateId &&
                       await db.Connections.AnyAsync(c => c.ConnectionId == e.AggregateId && c.AcceptedRequestId == d.ConnectionRequestId, cancellationToken);
            case "Conversation":
                return d.ConversationId == e.AggregateId &&
                       await db.Messages.AnyAsync(m => m.MessageId == d.MessageId && m.ConnectionId == e.AggregateId &&
                                                       m.SenderId == e.ActorUserId, cancellationToken);
            case "HelpRequest":
                if (d.HelpRequestId != e.AggregateId ||
                    !await db.HelpRequests.AnyAsync(r => r.Id == e.AggregateId, cancellationToken)) return false;
                if (d.HelpOfferId is Guid offer &&
                    !await db.HelpOffers.AnyAsync(o => o.Id == offer && o.HelpRequestId == e.AggregateId, cancellationToken)) return false;
                if (d.AssignmentId is Guid assignment &&
                    !await db.HelpAssignments.AnyAsync(a => a.Id == assignment && a.HelpRequestId == e.AggregateId, cancellationToken)) return false;
                return true;
            default:
                return false;
        }
    }

    public async Task<bool> IsEligibleRecipientAsync(NotificationEventDto e, Guid recipientUserId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.ActorUserId is Guid actor && (actor == recipientUserId || await Blocked(actor, recipientUserId, cancellationToken)))
            return false;
        var d = e.Data;
        var now = clock.GetUtcNow();
        switch (e.EventType)
        {
            case NotificationEventTypes.ConnectionRequested:
                return await db.ConnectionRequests.AnyAsync(r => r.RequestId == d.ConnectionRequestId && r.RecipientId == recipientUserId, cancellationToken);
            case NotificationEventTypes.ConnectionAccepted:
                return await db.ConnectionRequests.AnyAsync(r => r.RequestId == d.ConnectionRequestId && r.SenderId == recipientUserId, cancellationToken);
            case NotificationEventTypes.ChatMessageCreated:
                return await db.Connections.AnyAsync(c => c.ConnectionId == d.ConversationId && c.Status == "Active" &&
                    (c.UserLowId == recipientUserId || c.UserHighId == recipientUserId), cancellationToken);
            case NotificationEventTypes.HelpOfferCreated:
                // FR13: Helping Mode ON and a still-pending offer, rechecked before inbox creation.
                return await db.HelpOffers.AnyAsync(o => o.Id == d.HelpOfferId && o.HelperUserId == recipientUserId &&
                           o.Status == HelpOfferStatus.Pending && o.ExpiresAt > now, cancellationToken) &&
                       await db.UserPreferences.AnyAsync(p => p.UserId == recipientUserId && p.HelpingModeEnabled, cancellationToken);
            case NotificationEventTypes.HelpAssignmentCreated:
                return await db.HelpRequests.AnyAsync(r => r.Id == d.HelpRequestId && r.RequesterUserId == recipientUserId, cancellationToken);
            case NotificationEventTypes.HelpRequestCompleted:
                return await db.HelpAssignments.AnyAsync(a => a.HelpRequestId == d.HelpRequestId && a.HelperUserId == recipientUserId, cancellationToken);
            case NotificationEventTypes.HelpRequestCancelled:
                return await db.HelpRequests.AnyAsync(r => r.Id == d.HelpRequestId && r.RequesterUserId == recipientUserId, cancellationToken) ||
                       await db.HelpAssignments.AnyAsync(a => a.HelpRequestId == d.HelpRequestId && a.HelperUserId == recipientUserId, cancellationToken) ||
                       await db.HelpOffers.AnyAsync(o => o.HelpRequestId == d.HelpRequestId && o.HelperUserId == recipientUserId, cancellationToken);
            default:
                return false;
        }
    }

    public async Task<bool> CanAccessTargetAsync(Guid userId, string targetType, Guid targetId, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        switch (targetType)
        {
            case "ConnectionRequest":
                var request = await db.ConnectionRequests.AsNoTracking().Where(r => r.RequestId == targetId)
                    .Select(r => new { r.SenderId, r.RecipientId }).SingleOrDefaultAsync(cancellationToken);
                return request is not null && (request.SenderId == userId || request.RecipientId == userId) &&
                       !await Blocked(request.SenderId, request.RecipientId, cancellationToken);
            case "Connection":
            case "Conversation":
                var connection = await db.Connections.AsNoTracking().Where(c => c.ConnectionId == targetId && c.Status == "Active")
                    .Select(c => new { c.UserLowId, c.UserHighId }).SingleOrDefaultAsync(cancellationToken);
                return connection is not null && (connection.UserLowId == userId || connection.UserHighId == userId) &&
                       !await Blocked(connection.UserLowId, connection.UserHighId, cancellationToken);
            case "HelpOffer":
                // Expired or withdrawn offers resolve as unavailable (Task 07 integration notes).
                return await db.HelpOffers.AnyAsync(o => o.Id == targetId && o.HelperUserId == userId &&
                    o.Status == HelpOfferStatus.Pending && o.ExpiresAt > now, cancellationToken);
            case "HelpRequest":
                return await db.HelpRequests.AnyAsync(r => r.Id == targetId && r.RequesterUserId == userId, cancellationToken) ||
                       await db.HelpAssignments.AnyAsync(a => a.HelpRequestId == targetId && a.HelperUserId == userId, cancellationToken);
            default:
                return false;
        }
    }

    public async Task<bool> IsPushTargetCurrentAsync(Guid userId, string eventType, string targetType, Guid targetId,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAccessTargetAsync(userId, targetType, targetId, cancellationToken)) return false;
        return eventType != NotificationEventTypes.HelpOfferCreated ||
               await db.UserPreferences.AnyAsync(p => p.UserId == userId && p.HelpingModeEnabled, cancellationToken);
    }
}

public sealed class DeviceRegistrationRepository(AppDbContext db, TimeProvider clock, DeviceTokenProtector protector)
    : IDeviceRegistrationRepository
{
    private static DeviceRegistrationContextDto Map(DeviceToken t) => new()
    {
        DeviceTokenId = t.DeviceTokenId, UserId = t.UserId, SessionId = t.SessionFamilyId,
        RegistrationGeneration = t.RegistrationGeneration, InstallationId = t.InstallationId, Platform = t.Platform,
        IsActive = t.IsActive, LastSeenAt = t.LastSeenAt.UtcDateTime, UpdatedAt = t.UpdatedAt.UtcDateTime
    };

    public async Task<DeviceRegistrationResponse> RegisterAsync(Guid userId, Guid sessionId, string installationId,
        DeviceRegistrationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.GetUtcNow();
        var hash = DeviceTokenProtector.Hash(request.Token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        // A token that moved to another installation supersedes the old registration.
        var others = await db.DeviceTokens.Where(t => t.TokenHash == hash && t.InstallationId != installationId).ToListAsync(cancellationToken);
        foreach (var other in others)
        {
            other.IsActive = false;
            other.TokenHash = DeviceTokenProtector.Tombstone();
            other.RegistrationGeneration = Guid.NewGuid();
            other.UpdatedAt = now;
        }

        var row = await db.DeviceTokens.SingleOrDefaultAsync(t => t.InstallationId == installationId, cancellationToken);
        if (row is null)
        {
            row = new DeviceToken
            {
                UserId = userId, SessionFamilyId = sessionId, RegistrationGeneration = Guid.NewGuid(),
                InstallationId = installationId, Platform = "android", ProtectedToken = protector.Protect(request.Token),
                TokenHash = hash, IsActive = true, CreatedAt = now, LastSeenAt = now, UpdatedAt = now
            };
            db.DeviceTokens.Add(row);
        }
        else
        {
            // Rebind or rotation: a new generation invalidates any queued attempt for the old binding,
            // so earlier work can never be redirected to a new account or session.
            var rebound = row.UserId != userId || row.SessionFamilyId != sessionId || !row.IsActive ||
                          !row.TokenHash.AsSpan().SequenceEqual(hash);
            row.UserId = userId;
            row.SessionFamilyId = sessionId;
            row.ProtectedToken = protector.Protect(request.Token);
            row.TokenHash = hash;
            row.IsActive = true;
            if (rebound) row.RegistrationGeneration = Guid.NewGuid();
            row.LastSeenAt = now;
            row.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return new DeviceRegistrationResponse { DeviceTokenId = row.DeviceTokenId, Active = true };
    }

    public async Task DeactivateAsync(Guid userId, Guid sessionId, string installationId, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        // Idempotent; another account's installation is never touched (and not disclosed).
        await db.DeviceTokens.Where(t => t.InstallationId == installationId && t.UserId == userId && t.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, false).SetProperty(t => t.UpdatedAt, now), cancellationToken);
    }

    public async Task RevokeSessionRegistrationsAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        await db.DeviceTokens.Where(t => t.UserId == userId && t.SessionFamilyId == sessionId && t.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, false).SetProperty(t => t.UpdatedAt, now), cancellationToken);
    }

    public async Task<IReadOnlyList<DeviceRegistrationContextDto>> GetActiveRegistrationsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        (await db.DeviceTokens.AsNoTracking().Where(t => t.UserId == userId && t.IsActive).ToListAsync(cancellationToken)).Select(Map).ToList();

    public async Task<DeviceRegistrationContextDto?> GetRegistrationAsync(Guid deviceTokenId, CancellationToken cancellationToken = default) =>
        await db.DeviceTokens.AsNoTracking().Where(t => t.DeviceTokenId == deviceTokenId).Select(t => Map(t)).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> IsCurrentRegistrationAsync(Guid userId, Guid sessionId, Guid deviceTokenId, Guid registrationGeneration,
        CancellationToken cancellationToken = default) =>
        db.DeviceTokens.AnyAsync(t => t.DeviceTokenId == deviceTokenId && t.UserId == userId && t.SessionFamilyId == sessionId &&
                                      t.RegistrationGeneration == registrationGeneration && t.IsActive, cancellationToken);

    public async Task<bool> DeactivateGenerationAsync(Guid deviceTokenId, Guid registrationGeneration, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        return await db.DeviceTokens.Where(t => t.DeviceTokenId == deviceTokenId && t.RegistrationGeneration == registrationGeneration && t.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, false).SetProperty(t => t.UpdatedAt, now), cancellationToken) == 1;
    }
}

public sealed class NotificationOutboxRepository(AppDbContext db) : INotificationOutboxRepository
{
    public async Task<IReadOnlyList<NotificationEventDto>> ClaimDueEventsAsync(Guid leaseOwner, DateTime utcNow, DateTime leaseUntil,
        int limit, CancellationToken cancellationToken = default)
    {
        var now = NotificationTime.Offset(utcNow);
        var until = NotificationTime.Offset(leaseUntil);
        var candidates = await db.OutboxEvents.AsNoTracking()
            .Where(e => (e.ProcessingStatus == "Pending" && e.NextAttemptAt <= now) ||
                        (e.ProcessingStatus == "Processing" && e.LeaseUntil <= now))
            .OrderBy(e => e.OccurredAt).Select(e => e.EventId).Take(limit).ToListAsync(cancellationToken);

        var claimed = new List<NotificationEventDto>();
        foreach (var id in candidates)
        {
            // Guarded claim with a fresh nonce: concurrent workers cannot both win.
            var rows = await db.OutboxEvents.Where(e => e.EventId == id &&
                    ((e.ProcessingStatus == "Pending" && e.NextAttemptAt <= now) ||
                     (e.ProcessingStatus == "Processing" && e.LeaseUntil <= now)))
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.ProcessingStatus, "Processing")
                    .SetProperty(e => e.LeaseOwner, leaseOwner).SetProperty(e => e.LeaseUntil, until)
                    .SetProperty(e => e.NextAttemptAt, (DateTimeOffset?)null).SetProperty(e => e.UpdatedAt, now), cancellationToken);
            if (rows != 1) continue;

            var row = await db.OutboxEvents.AsNoTracking().SingleAsync(e => e.EventId == id, cancellationToken);
            try
            {
                claimed.Add(new NotificationEventDto
                {
                    EventId = row.EventId, SchemaVersion = row.SchemaVersion, EventType = row.EventType,
                    AggregateType = row.AggregateType, AggregateId = row.AggregateId, ActorUserId = row.ActorUserId,
                    OccurredAt = row.OccurredAt.UtcDateTime, ExpiresAt = row.ExpiresAt.UtcDateTime,
                    RecipientUserIds = JsonSerializer.Deserialize<Guid[]>(row.RecipientUserIdsJson)
                        ?? throw new ValidationException("Recipients required."),
                    Data = NotificationEventJsonCodec.DeserializeData(row.EventType, row.DataJson)
                });
            }
            catch (Exception exception) when (exception is ValidationException or JsonException)
            {
                await QuarantineAsync(id, leaseOwner, "MALFORMED_EVENT", utcNow, cancellationToken);
            }
        }
        return claimed;
    }

    public async Task<bool> CommitProcessedEventAsync(Guid eventId, Guid leaseOwner, IReadOnlyCollection<Guid> eligibleRecipientIds,
        DateTime utcNow, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eligibleRecipientIds);
        var now = NotificationTime.Offset(utcNow);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var outbox = await db.OutboxEvents.AsNoTracking().SingleOrDefaultAsync(e => e.EventId == eventId, cancellationToken);
        if (outbox is null || outbox.ProcessingStatus != "Processing" || outbox.LeaseOwner != leaseOwner || outbox.LeaseUntil <= now)
            return false;

        var data = NotificationEventJsonCodec.DeserializeData(outbox.EventType, outbox.DataJson);
        var content = NotificationContentPolicy.Create(outbox.EventType, data);
        foreach (var recipient in eligibleRecipientIds.Distinct())
        {
            if (content is null) break;
            // Serialize inbox insertion per user (Task 07 section 08A) so CreatedAt strictly increases.
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP (1) 1 FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [UserId] = {recipient}", cancellationToken);
            if (await db.Notifications.AnyAsync(n => n.EventId == eventId && n.RecipientUserId == recipient, cancellationToken))
                continue;

            var last = await db.Notifications.Where(n => n.RecipientUserId == recipient)
                .MaxAsync(n => (DateTimeOffset?)n.CreatedAt, cancellationToken);
            var createdAt = last is DateTimeOffset previous && previous >= now ? previous.AddTicks(1) : now;
            var notification = new Notification
            {
                EventId = eventId, RecipientUserId = recipient, Category = content.Category, Summary = content.Summary,
                TargetType = content.TargetType, TargetId = content.TargetId, CreatedAt = createdAt, ExpiresAt = outbox.ExpiresAt
            };
            db.Notifications.Add(notification);

            var preference = await db.NotificationPreferences.AsNoTracking().Where(p => p.UserId == recipient)
                .Select(p => new NotificationPreferenceDto
                {
                    PushEnabled = p.PushEnabled, ConnectMePush = p.ConnectMePush, ChatPush = p.ChatPush,
                    HelpMePush = p.HelpMePush, Version = p.Version
                }).SingleOrDefaultAsync(cancellationToken);
            var devices = await NotificationSessions.ActiveDevices(db, utcNow).Where(t => t.UserId == recipient)
                .Select(t => new { t.DeviceTokenId, t.SessionFamilyId, t.RegistrationGeneration }).ToListAsync(cancellationToken);

            string? suppression = now >= outbox.ExpiresAt ? "PUSH_EXPIRED"
                : preference is null || !NotificationPreferencePolicy.IsPushEnabled(preference, outbox.EventType) ? "PUSH_DISABLED"
                : devices.Count == 0 ? "NO_ACTIVE_DEVICE" : null;
            if (suppression is not null)
            {
                db.DeliveryLogs.Add(new DeliveryLog
                {
                    NotificationId = notification.NotificationId, RecipientUserId = recipient, AttemptNo = 1,
                    Status = NotificationDeliveryStatus.Suppressed, CreatedAt = now, UpdatedAt = now, CompletedAt = now,
                    ErrorCode = suppression
                });
                continue;
            }
            foreach (var device in devices)
                db.DeliveryLogs.Add(new DeliveryLog
                {
                    NotificationId = notification.NotificationId, RecipientUserId = recipient, DeviceTokenId = device.DeviceTokenId,
                    SessionFamilyId = device.SessionFamilyId, RegistrationGeneration = device.RegistrationGeneration,
                    AttemptNo = 1, Status = NotificationDeliveryStatus.Pending, CreatedAt = now, UpdatedAt = now, NextAttemptAt = now
                });
        }

        await db.SaveChangesAsync(cancellationToken);
        var processed = await db.OutboxEvents.Where(e => e.EventId == eventId && e.ProcessingStatus == "Processing" && e.LeaseOwner == leaseOwner)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ProcessingStatus, "Processed").SetProperty(e => e.ProcessedAt, now)
                .SetProperty(e => e.LeaseOwner, (Guid?)null).SetProperty(e => e.LeaseUntil, (DateTimeOffset?)null)
                .SetProperty(e => e.FailureCode, (string?)null).SetProperty(e => e.UpdatedAt, now), cancellationToken);
        if (processed != 1)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return false;
        }
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return true;
    }

    public async Task<bool> QuarantineAsync(Guid eventId, Guid leaseOwner, string failureCode, DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var now = NotificationTime.Offset(utcNow);
        return await db.OutboxEvents.Where(e => e.EventId == eventId && e.ProcessingStatus == "Processing" && e.LeaseOwner == leaseOwner)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ProcessingStatus, "Quarantined").SetProperty(e => e.FailureCode, failureCode)
                .SetProperty(e => e.LeaseOwner, (Guid?)null).SetProperty(e => e.LeaseUntil, (DateTimeOffset?)null)
                .SetProperty(e => e.NextAttemptAt, (DateTimeOffset?)null).SetProperty(e => e.UpdatedAt, now), cancellationToken) == 1;
    }

    public async Task<bool> RecordProcessingFailureAsync(Guid eventId, Guid leaseOwner, string failureCode, DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var now = NotificationTime.Offset(utcNow);
        var retryCount = await db.OutboxEvents.Where(e => e.EventId == eventId && e.ProcessingStatus == "Processing" && e.LeaseOwner == leaseOwner)
            .Select(e => (int?)e.RetryCount).SingleOrDefaultAsync(cancellationToken);
        if (retryCount is null) return false;
        var next = NotificationOutboxPolicy.GetNextProcessingRetry(retryCount.Value, utcNow);
        if (next is null) return await QuarantineAsync(eventId, leaseOwner, "PROCESSING_RETRY_EXHAUSTED", utcNow, cancellationToken);
        var nextAt = NotificationTime.Offset(next.Value);
        return await db.OutboxEvents.Where(e => e.EventId == eventId && e.ProcessingStatus == "Processing" && e.LeaseOwner == leaseOwner &&
                                               e.RetryCount == retryCount.Value)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ProcessingStatus, "Pending").SetProperty(e => e.RetryCount, e => e.RetryCount + 1)
                .SetProperty(e => e.NextAttemptAt, nextAt).SetProperty(e => e.FailureCode, failureCode)
                .SetProperty(e => e.LeaseOwner, (Guid?)null).SetProperty(e => e.LeaseUntil, (DateTimeOffset?)null)
                .SetProperty(e => e.UpdatedAt, now), cancellationToken) == 1;
    }

    public async Task<bool> TryRenewLeaseAsync(Guid eventId, Guid leaseOwner, DateTime utcNow, DateTime newLeaseUntil,
        CancellationToken cancellationToken = default)
    {
        var now = NotificationTime.Offset(utcNow);
        var until = NotificationTime.Offset(newLeaseUntil);
        return await db.OutboxEvents.Where(e => e.EventId == eventId && e.ProcessingStatus == "Processing" &&
                                               e.LeaseOwner == leaseOwner && e.LeaseUntil > now)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.LeaseUntil, until).SetProperty(e => e.UpdatedAt, now), cancellationToken) == 1;
    }
}

public sealed class NotificationDeliveryRepository(AppDbContext db, DeviceTokenProtector protector) : INotificationDeliveryRepository
{
    private static readonly string[] Waiting = [NotificationDeliveryStatus.Pending, NotificationDeliveryStatus.RetryPending];

    private static NotificationDeliveryDto Map(DeliveryLog l) => new()
    {
        DeliveryLogId = l.DeliveryLogId, NotificationId = l.NotificationId, RecipientUserId = l.RecipientUserId,
        DeviceTokenId = l.DeviceTokenId, SessionId = l.SessionFamilyId, RegistrationGeneration = l.RegistrationGeneration,
        AttemptNo = l.AttemptNo, Status = l.Status, CreatedAt = l.CreatedAt.UtcDateTime, UpdatedAt = l.UpdatedAt.UtcDateTime,
        NextAttemptAt = l.NextAttemptAt?.UtcDateTime, CompletedAt = l.CompletedAt?.UtcDateTime, LeaseOwner = l.LeaseOwner,
        LeaseUntil = l.LeaseUntil?.UtcDateTime, ProviderMessageId = l.ProviderMessageId, ErrorCode = l.ErrorCode
    };

    // Live claim + current registration owned by the recipient with an eligible session.
    private IQueryable<DeliveryLog> Sendable(Guid deliveryLogId, Guid leaseOwner, DateTime utcNow)
    {
        var now = NotificationTime.Offset(utcNow);
        return from l in db.DeliveryLogs
               join t in NotificationSessions.ActiveDevices(db, utcNow) on l.DeviceTokenId equals t.DeviceTokenId
               where l.DeliveryLogId == deliveryLogId && l.Status == NotificationDeliveryStatus.Sending &&
                     l.LeaseOwner == leaseOwner && l.LeaseUntil > now &&
                     t.UserId == l.RecipientUserId && t.SessionFamilyId == l.SessionFamilyId &&
                     t.RegistrationGeneration == l.RegistrationGeneration
               select l;
    }

    public async Task<IReadOnlyList<NotificationDeliveryDto>> ClaimDueAttemptsAsync(Guid leaseOwner, DateTime utcNow, DateTime leaseUntil,
        int limit, CancellationToken cancellationToken = default)
    {
        var now = NotificationTime.Offset(utcNow);
        var until = NotificationTime.Offset(leaseUntil);
        var candidates = await db.DeliveryLogs.AsNoTracking()
            .Where(l => Waiting.Contains(l.Status) && l.NextAttemptAt <= now && l.DeviceTokenId != null)
            .OrderBy(l => l.NextAttemptAt).Select(l => l.DeliveryLogId).Take(limit).ToListAsync(cancellationToken);
        var claimed = new List<NotificationDeliveryDto>();
        foreach (var id in candidates)
        {
            var rows = await db.DeliveryLogs.Where(l => l.DeliveryLogId == id && Waiting.Contains(l.Status) && l.NextAttemptAt <= now)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, NotificationDeliveryStatus.Sending)
                    .SetProperty(l => l.LeaseOwner, leaseOwner).SetProperty(l => l.LeaseUntil, until)
                    .SetProperty(l => l.NextAttemptAt, (DateTimeOffset?)null).SetProperty(l => l.UpdatedAt, now), cancellationToken);
            if (rows == 1)
                claimed.Add(Map(await db.DeliveryLogs.AsNoTracking().SingleAsync(l => l.DeliveryLogId == id, cancellationToken)));
        }
        return claimed;
    }

    public Task<bool> CanSendAttemptAsync(Guid deliveryLogId, Guid leaseOwner, DateTime utcNow, CancellationToken cancellationToken = default) =>
        Sendable(deliveryLogId, leaseOwner, utcNow).AnyAsync(cancellationToken);

    public async Task<string?> GetAuthorizedPushTokenAsync(Guid deliveryLogId, Guid leaseOwner, DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var protectedToken = await (from l in Sendable(deliveryLogId, leaseOwner, utcNow)
                                    join t in db.DeviceTokens on l.DeviceTokenId equals t.DeviceTokenId
                                    select t.ProtectedToken).SingleOrDefaultAsync(cancellationToken);
        return protectedToken is null ? null : protector.Unprotect(protectedToken);
    }

    public async Task<bool> FinalizeAttemptAsync(Guid deliveryLogId, Guid leaseOwner, Guid registrationGeneration, string finalStatus,
        string? errorCode, string? providerMessageId, DateTime utcNow, DateTime? nextAttemptAt, CancellationToken cancellationToken = default)
    {
        if (!NotificationDeliveryStatus.IsTerminal(finalStatus)) throw new ValidationException("Terminal status required.");
        var now = NotificationTime.Offset(utcNow);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var row = await db.DeliveryLogs.AsNoTracking().SingleOrDefaultAsync(l => l.DeliveryLogId == deliveryLogId &&
            l.Status == NotificationDeliveryStatus.Sending && l.LeaseOwner == leaseOwner &&
            l.RegistrationGeneration == registrationGeneration, cancellationToken);
        if (row is null) return false;   // a late worker cannot finalize a replaced lease

        var accepted = finalStatus == NotificationDeliveryStatus.ProviderAccepted;
        await db.DeliveryLogs.Where(l => l.DeliveryLogId == deliveryLogId && l.LeaseOwner == leaseOwner)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, finalStatus).SetProperty(l => l.CompletedAt, now)
                .SetProperty(l => l.LeaseOwner, (Guid?)null).SetProperty(l => l.LeaseUntil, (DateTimeOffset?)null)
                .SetProperty(l => l.ErrorCode, accepted ? null : errorCode)
                .SetProperty(l => l.ProviderMessageId, accepted ? providerMessageId : null)
                .SetProperty(l => l.UpdatedAt, now), cancellationToken);
        AddSuccessor(row, nextAttemptAt, now);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return true;
    }

    public async Task<int> RecoverExpiredLeasesAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var now = NotificationTime.Offset(utcNow);
        var expired = await db.DeliveryLogs.AsNoTracking()
            .Where(l => l.Status == NotificationDeliveryStatus.Sending && l.LeaseUntil <= now).ToListAsync(cancellationToken);
        var recovered = 0;
        foreach (var row in expired)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var expiresAt = await db.Notifications.Where(n => n.NotificationId == row.NotificationId)
                .Select(n => n.ExpiresAt).SingleAsync(cancellationToken);
            var eligible = await db.DeviceTokens.AnyAsync(t => t.DeviceTokenId == row.DeviceTokenId && t.IsActive &&
                t.UserId == row.RecipientUserId && t.RegistrationGeneration == row.RegistrationGeneration, cancellationToken);
            var decision = NotificationLeasePolicy.DecideRecovery(Map(row), eligible, utcNow, expiresAt.UtcDateTime);
            var rows = await db.DeliveryLogs.Where(l => l.DeliveryLogId == row.DeliveryLogId &&
                    l.Status == NotificationDeliveryStatus.Sending && l.LeaseOwner == row.LeaseOwner)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, decision.FinalStatus).SetProperty(l => l.CompletedAt, now)
                    .SetProperty(l => l.LeaseOwner, (Guid?)null).SetProperty(l => l.LeaseUntil, (DateTimeOffset?)null)
                    .SetProperty(l => l.ErrorCode, decision.ErrorCode).SetProperty(l => l.UpdatedAt, now), cancellationToken);
            if (rows != 1) { await transaction.RollbackAsync(CancellationToken.None); continue; }
            AddSuccessor(row, decision.NextAttemptAt, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            db.ChangeTracker.Clear();
            recovered++;
        }
        return recovered;
    }

    public async Task<bool> TryRenewLeaseAsync(Guid deliveryLogId, Guid leaseOwner, Guid registrationGeneration, DateTime utcNow,
        DateTime newLeaseUntil, CancellationToken cancellationToken = default)
    {
        var now = NotificationTime.Offset(utcNow);
        var until = NotificationTime.Offset(newLeaseUntil);
        return await db.DeliveryLogs.Where(l => l.DeliveryLogId == deliveryLogId && l.Status == NotificationDeliveryStatus.Sending &&
                                               l.LeaseOwner == leaseOwner && l.RegistrationGeneration == registrationGeneration &&
                                               l.LeaseUntil > now)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.LeaseUntil, until).SetProperty(l => l.UpdatedAt, now), cancellationToken) == 1;
    }

    // One new row per retry; old rows are never reopened or renumbered (Task 07 section 17).
    private void AddSuccessor(DeliveryLog row, DateTime? nextAttemptAt, DateTimeOffset now)
    {
        if (nextAttemptAt is null || row.AttemptNo >= NotificationRetryPolicy.MaximumAttempts) return;
        db.DeliveryLogs.Add(new DeliveryLog
        {
            NotificationId = row.NotificationId, RecipientUserId = row.RecipientUserId, DeviceTokenId = row.DeviceTokenId,
            SessionFamilyId = row.SessionFamilyId, RegistrationGeneration = row.RegistrationGeneration,
            AttemptNo = row.AttemptNo + 1, Status = NotificationDeliveryStatus.RetryPending, CreatedAt = now, UpdatedAt = now,
            NextAttemptAt = NotificationTime.Offset(nextAttemptAt.Value)
        });
    }
}
