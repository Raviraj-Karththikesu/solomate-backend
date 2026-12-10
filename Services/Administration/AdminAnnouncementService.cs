using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services.ConnectMe.Support;

namespace Solo_Mate_backend.Services.Administration;

public sealed class AdminAnnouncementRequest
{
    [Required, MaxLength(AdminAnnouncementService.MaxLength)]
    public string Message { get; init; } = string.Empty;
}

public sealed class AdminAnnouncementDto
{
    public Guid AnnouncementId { get; init; }
    public string Message { get; init; } = string.Empty;
    public Guid? SentBy { get; init; }
    public DateTimeOffset SentAt { get; init; }

    /// <summary>Travelers whose inbox received it.</summary>
    public int Recipients { get; init; }

    /// <summary>Recipients who have opened or cleared it.</summary>
    public int Read { get; init; }
}

public interface IAdminAnnouncementService
{
    Task<IReadOnlyList<AdminAnnouncementDto>> ListAsync(ClaimsPrincipal principal, CancellationToken ct);
    Task<AdminAnnouncementDto> SendAsync(ClaimsPrincipal principal, AdminAnnouncementRequest request, CancellationToken ct);
}

/// <summary>
/// Admin announcements to travelers, written straight into each traveler's existing
/// notification inbox (in-app only, no push). The announcement row is an outbox event
/// that is already "Processed", so the notification worker never picks it up, and the
/// existing notification code is not changed. The text is the inbox summary, which the
/// app already shows as it is.
/// </summary>
public sealed class AdminAnnouncementService(
    AppDbContext db,
    IAdminAuditRepository eligibility,
    ILogger<AdminAnnouncementService> logger) : IAdminAnnouncementService
{
    public const string EventType = "admin.announcement";
    public const string AggregateType = "Announcement";
    public const string Category = "announcement";
    public const string AuditAction = "AnnouncementSent";
    public const int MaxLength = 240;
    private const int BatchSize = 50;
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan DuplicateWindow = TimeSpan.FromMinutes(10);

    private sealed record Payload(string Message);

    private async Task<Guid> AuthorizeAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var actor = await Policies.AdminAuditAuthorizationPolicy
            .ResolveAuthorizedAdministratorAsync(principal, eligibility, ct)
            ?? throw new AdminRequestException(AdminFailure.Forbidden);
        if (!await db.IsEligibleAsync(actor, ct))
        {
            throw new AdminRequestException(AdminFailure.Forbidden);
        }
        return actor;
    }

    private static string? Clean(string? value)
    {
        var text = (value ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (text.Length is 0 or > MaxLength) return null;
        if (text.Any(c => char.IsControl(c) && c != '\n')) return null;
        return text;
    }

    private static string MessageOf(string json)
    {
        try { return JsonSerializer.Deserialize<Payload>(json)?.Message ?? string.Empty; }
        catch (JsonException) { return string.Empty; }
    }

    public async Task<IReadOnlyList<AdminAnnouncementDto>> ListAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        await AuthorizeAsync(principal, ct);
        var rows = await db.OutboxEvents.AsNoTracking()
            .Where(e => e.EventType == EventType)
            .OrderByDescending(e => e.OccurredAt)
            .Take(50)
            .Select(e => new
            {
                e.EventId, e.ActorUserId, e.OccurredAt, e.DataJson,
                Recipients = db.Notifications.Count(n => n.EventId == e.EventId),
                Read = db.Notifications.Count(n => n.EventId == e.EventId && n.ReadAt != null)
            })
            .ToListAsync(ct);

        return rows.Select(r => new AdminAnnouncementDto
        {
            AnnouncementId = r.EventId, Message = MessageOf(r.DataJson), SentBy = r.ActorUserId,
            SentAt = r.OccurredAt, Recipients = r.Recipients, Read = r.Read
        }).ToList();
    }

    public async Task<AdminAnnouncementDto> SendAsync(ClaimsPrincipal principal, AdminAnnouncementRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await AuthorizeAsync(principal, ct);
        var message = Clean(request.Message) ?? throw new AdminRequestException(AdminFailure.InvalidInput);
        var data = JsonSerializer.Serialize(new Payload(message));
        var now = DateTimeOffset.UtcNow;

        // A double click or a retried request must not send the same text twice.
        var recentSince = now - DuplicateWindow;
        var recent = await db.OutboxEvents.AsNoTracking()
            .Where(e => e.EventType == EventType && e.OccurredAt >= recentSince)
            .Select(e => e.DataJson).ToListAsync(ct);
        if (recent.Any(json => MessageOf(json) == message))
        {
            throw new AdminRequestException(AdminFailure.Conflict);
        }

        var eventId = Guid.NewGuid();
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct))
        {
            db.OutboxEvents.Add(new OutboxEvent
            {
                EventId = eventId, EventType = EventType, AggregateType = AggregateType, AggregateId = eventId,
                ActorUserId = actor, DataJson = data, OccurredAt = now, ExpiresAt = now + Lifetime,
                ProcessingStatus = "Processed", ProcessedAt = now, NextAttemptAt = null,
                CreatedAt = now, UpdatedAt = now
            });
            db.AdminAuditEvents.Add(new AdminAuditEvent
            {
                ActorUserId = actor, Action = AuditAction, TargetType = AggregateType, TargetId = eventId,
                CreatedAt = now, CorrelationId = Guid.NewGuid().ToString("N")
            });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }

        // Same audience the traveler notification endpoints accept, minus the support chat account.
        var supportEmail = SupportChatService.SupportEmail;
        var recipients = await db.Users.AsNoTracking()
            .Where(u => u.Email != supportEmail && !u.Email.EndsWith("@solomate.local") && u.IsActive && u.IsEmailVerified && u.Role == UserRole.Traveler &&
                        !db.AccountRestrictions.Any(r => r.UserId == u.UserId && r.EndedAt == null))
            .Select(u => u.UserId).ToListAsync(ct);

        foreach (var batch in recipients.Chunk(BatchSize))
        {
            try
            {
                await DeliverAsync(eventId, batch, message, now + Lifetime, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                db.ChangeTracker.Clear();
                logger.LogWarning("Announcement batch failed: {Error}", ex.GetType().Name);
            }
        }

        var delivered = await db.Notifications.CountAsync(n => n.EventId == eventId, ct);
        return new AdminAnnouncementDto
        {
            AnnouncementId = eventId, Message = message, SentBy = actor, SentAt = now, Recipients = delivered
        };
    }

    // Mirrors the notification worker's inbox insert: per-user lock so each
    // traveler's inbox times strictly increase (the inbox cursor relies on it).
    private async Task DeliverAsync(Guid eventId, IReadOnlyList<Guid> batch, string message, DateTimeOffset expiresAt,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var now = DateTimeOffset.UtcNow;
        foreach (var recipient in batch)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT TOP (1) 1 FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [UserId] = {recipient}", ct);
            if (await db.Notifications.AnyAsync(n => n.EventId == eventId && n.RecipientUserId == recipient, ct))
                continue;
            var last = await db.Notifications.Where(n => n.RecipientUserId == recipient)
                .MaxAsync(n => (DateTimeOffset?)n.CreatedAt, ct);
            db.Notifications.Add(new Notification
            {
                EventId = eventId, RecipientUserId = recipient, Category = Category, Summary = message,
                TargetType = AggregateType, TargetId = eventId,
                CreatedAt = last is DateTimeOffset previous && previous >= now ? previous.AddTicks(1) : now,
                ExpiresAt = expiresAt
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }
}
