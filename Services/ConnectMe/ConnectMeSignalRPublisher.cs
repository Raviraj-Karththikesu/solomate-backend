using System.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Hubs;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;

namespace Solo_Mate_backend.Services.ConnectMe;

public sealed class ConnectMeSignalRPublisher(
    ConnectMeSignalRRegistry registry,
    IServiceScopeFactory scopes,
    IHubContext<ChatHub> hub,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<ConnectMeSignalRPublisher> logger)
{
    private bool Enabled =>
        environment.IsDevelopment() &&
        configuration.GetValue<bool>("Jwt:Enabled") &&
        configuration.GetValue<bool>("ConnectMe:Enabled") &&
        configuration.GetValue<bool>("ConnectMe:SignalR:Enabled");

    private async Task<bool> ActiveConversationAsync(
        AppDbContext db,
        Guid actorId,
        Guid recipientId,
        Guid conversationId,
        CancellationToken ct)
    {
        return await db.Connections.AsNoTracking()
            .AnyAsync(connection =>
                connection.ConnectionId == conversationId &&
                connection.Status == "Active" &&
                connection.UserLowId != connection.UserHighId &&
                (
                    connection.UserLowId == actorId ||
                    connection.UserHighId == actorId
                ) &&
                (
                    connection.UserLowId == recipientId ||
                    connection.UserHighId == recipientId
                ) &&
                db.Users.Any(user =>
                    user.UserId == connection.UserLowId &&
                    user.IsActive &&
                    user.IsEmailVerified &&
                    user.Role == UserRole.Traveler &&
                    !db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)) &&
                db.Users.Any(user =>
                    user.UserId == connection.UserHighId &&
                    user.IsActive &&
                    user.IsEmailVerified &&
                    user.Role == UserRole.Traveler &&
                    !db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)) &&
                !db.Blocks.Any(block =>
                    (
                        block.BlockerId == connection.UserLowId &&
                        block.BlockedId == connection.UserHighId
                    ) ||
                    (
                        block.BlockerId == connection.UserHighId &&
                        block.BlockedId == connection.UserLowId
                    )),
                ct);
    }

    public async Task RefreshConversationAsync(
        Guid actorId,
        Guid conversationId)
    {
        if (!Enabled ||
            actorId == Guid.Empty ||
            conversationId == Guid.Empty)
        {
            return;
        }

        try
        {
            using var timeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(5));

            var ct = timeout.Token;

            var subscribers =
                registry.GetConversationSubscribers(
                    conversationId);

            foreach (var recipient in subscribers)
            {
                ct.ThrowIfCancellationRequested();

                if (!registry.IsSubscribed(
                        recipient.ConnectionId,
                        recipient.UserId,
                        conversationId))
                {
                    continue;
                }

                await using var scope =
                    scopes.CreateAsyncScope();

                var db = scope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

                var sessions = scope.ServiceProvider
                    .GetRequiredService<IRefreshSessionRepository>();

                var clock = scope.ServiceProvider
                    .GetService<TimeProvider>()
                    ?? TimeProvider.System;

                var now = clock.GetUtcNow();

                if (recipient.ExpiresAtUnixSeconds <=
                    now.ToUnixTimeSeconds())
                {
                    registry.Remove(
                        recipient.ConnectionId);

                    continue;
                }

                // This transaction contains read-only delivery
                // authorization, not message persistence.
                // SQL locks serialize eligibility checks against
                // conflicting relationship/account changes.
                await using var authorization =
                    await db.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable, ct);

                bool sessionValid =
                    await sessions.IsBearerEligibleAsync(
                        recipient.UserId,
                        recipient.TokenFamilyId,
                        UserRole.Traveler,
                        now.UtcDateTime,
                        ct);

                if (!sessionValid)
                {
                    registry.Remove(
                        recipient.ConnectionId);

                    continue;
                }

                bool allowed =
                    await ActiveConversationAsync(
                        db,
                        actorId,
                        recipient.UserId,
                        conversationId,
                        ct);

                if (!allowed)
                {
                    registry.Unsubscribe(
                        recipient.ConnectionId,
                        conversationId);

                    continue;
                }

                if (!registry.IsSubscribed(
                        recipient.ConnectionId,
                        recipient.UserId,
                        conversationId) ||
                    recipient.ExpiresAtUnixSeconds <=
                        clock.GetUtcNow().ToUnixTimeSeconds())
                {
                    continue;
                }

                // No message text, sender ID, message ID,
                // attachment key, contact or location payload.
                // Delivery is addressed to one connection only.
                await hub.Clients
                    .Client(recipient.ConnectionId)
                    .SendAsync(
                        "ConnectMeRefreshRequired",
                        cancellationToken: ct);

                await authorization.CommitAsync(ct);
            }
        }
        catch (Exception ex)
        {
            // The original REST operation has already committed.
            // Delivery failure cannot change its success response.
            logger.LogWarning(
                "Connect Me refresh delivery unavailable. Error type: {ErrorType}",
                ex.GetType().Name);
        }
    }

    public async Task RefreshMessageAsync(
        Guid actorId,
        Guid messageId)
    {
        if (!Enabled || messageId == Guid.Empty)
            return;

        try
        {
            using var timeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(5));

            await using var scope =
                scopes.CreateAsyncScope();

            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            Guid? conversationId =
                await db.Messages.AsNoTracking()
                    .Where(message =>
                        message.MessageId == messageId)
                    .Select(message =>
                        (Guid?)message.ConnectionId)
                    .SingleOrDefaultAsync(timeout.Token);

            if (conversationId.HasValue)
            {
                await RefreshConversationAsync(
                    actorId,
                    conversationId.Value);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                "Connect Me receipt refresh unavailable. Error type: {ErrorType}",
                ex.GetType().Name);
        }
    }

    public async Task RevokeConversationAsync(
        Guid conversationId)
    {
        if (!Enabled || conversationId == Guid.Empty)
            return;

        var subscribers =
            registry.GetConversationSubscribers(
                conversationId);

        // Revoke the authoritative subscription registry first.
        // The publisher never sends to SignalR groups.
        registry.RevokeConversation(conversationId);

        try
        {
            using var timeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(5));

            foreach (var recipient in subscribers)
            {
                await hub.Groups.RemoveFromGroupAsync(
                    recipient.ConnectionId,
                    $"connectme:conversation:{conversationId:N}",
                    timeout.Token);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                "Connect Me group cleanup unavailable. Error type: {ErrorType}",
                ex.GetType().Name);
        }
    }

    public async Task RevokePairAsync(
        Guid actorId,
        Guid otherUserId)
    {
        if (!Enabled ||
            actorId == Guid.Empty ||
            otherUserId == Guid.Empty)
        {
            return;
        }

        try
        {
            using var timeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(5));

            await using var scope =
                scopes.CreateAsyncScope();

            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var conversations =
                await db.Connections.AsNoTracking()
                    .Where(connection =>
                        (
                            connection.UserLowId == actorId &&
                            connection.UserHighId == otherUserId
                        ) ||
                        (
                            connection.UserLowId == otherUserId &&
                            connection.UserHighId == actorId
                        ))
                    .Select(connection =>
                        connection.ConnectionId)
                    .ToListAsync(timeout.Token);

            foreach (var conversationId in conversations)
            {
                await RevokeConversationAsync(
                    conversationId);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                "Connect Me relationship cleanup unavailable. Error type: {ErrorType}",
                ex.GetType().Name);
        }
    }
}