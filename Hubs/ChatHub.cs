using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;
using Solo_Mate_backend.Services.Authentication;
using System.Security.Claims;
using Solo_Mate_backend.Services.ConnectMe;

namespace Solo_Mate_backend.Hubs;

[Authorize(Roles = AuthConstants.Roles.Traveler)]
public sealed class ChatHub : Hub
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly IServiceProvider _services;
    private readonly TimeProvider _clock;

    private ConnectMeSignalRRegistry Registry =>
        _services.GetRequiredService<
            ConnectMeSignalRRegistry>();

    public ChatHub(
        AppDbContext db,
        IConfiguration configuration,
        IHostEnvironment environment,
        IServiceProvider services)
    {
        _db = db;
        _configuration = configuration;
        _environment = environment;
        _services = services;

        _clock = services.GetService<TimeProvider>()
            ?? TimeProvider.System;
    }

    private async Task<Guid> RequireActorAsync()
    {
        if (!_environment.IsDevelopment() ||
            !_configuration.GetValue<bool>("Jwt:Enabled") ||
            !_configuration.GetValue<bool>("ConnectMe:Enabled") ||
            !_configuration.GetValue<bool>("ConnectMe:SignalR:Enabled"))
        {
            throw new HubException("HUB_UNAVAILABLE");
        }

        if (Context.User?.Identity?.IsAuthenticated != true ||
            !Context.User.IsInRole(AuthConstants.Roles.Traveler))
        {
            throw new HubException("ACCESS_DENIED");
        }

        var subjects = Context.User.FindAll("sub").ToArray();

        var families = Context.User.FindAll("sid").ToArray();

        if (subjects.Length != 1 ||
            families.Length != 1 ||
            !Guid.TryParseExact(
                subjects[0].Value, "D", out var actorId) ||
            !Guid.TryParseExact(
                families[0].Value, "D", out var familyId) ||
            actorId == Guid.Empty ||
            familyId == Guid.Empty)
        {
            throw new HubException("ACCESS_DENIED");
        }

        var expiry = Context.User.FindAll("exp").ToArray();

        if (expiry.Length != 1 ||
            !long.TryParse(expiry[0].Value, out var expires) ||
            expires <= _clock.GetUtcNow().ToUnixTimeSeconds())
        {
            throw new HubException("ACCESS_DENIED");
        }

        var sessions = _services
            .GetRequiredService<IRefreshSessionRepository>();

        bool sessionValid = await sessions.IsBearerEligibleAsync(
            actorId,
            familyId,
            UserRole.Traveler,
            _clock.GetUtcNow().UtcDateTime,
            Context.ConnectionAborted);

        bool actorEligible = await _db.Users
            .AsNoTracking()
            .AnyAsync(user =>
                user.UserId == actorId &&
                user.IsActive &&
                user.IsEmailVerified &&
                user.Role == UserRole.Traveler &&
                !_db.AccountRestrictions.Any(restriction =>
                    restriction.UserId == actorId &&
                    restriction.EndedAt == null),
                Context.ConnectionAborted);

        if (!sessionValid || !actorEligible)
        {
            throw new HubException("ACCESS_DENIED");
        }

        return actorId;
    }

    private async Task RequireConversationAsync(
        Guid actorId,
        Guid conversationId)
    {
        if (conversationId == Guid.Empty)
        {
            throw new HubException("ACCESS_DENIED");
        }

        bool allowed = await _db.Connections
            .AsNoTracking()
            .AnyAsync(connection =>
                connection.ConnectionId == conversationId &&
                connection.Status == "Active" &&
                connection.UserLowId != connection.UserHighId &&
                (
                    connection.UserLowId == actorId ||
                    connection.UserHighId == actorId
                ) &&
                _db.Users.Any(user =>
                    user.UserId == connection.UserLowId &&
                    user.IsActive &&
                    user.IsEmailVerified &&
                    user.Role == UserRole.Traveler &&
                    !_db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)) &&
                _db.Users.Any(user =>
                    user.UserId == connection.UserHighId &&
                    user.IsActive &&
                    user.IsEmailVerified &&
                    user.Role == UserRole.Traveler &&
                    !_db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)) &&
                !_db.Blocks.Any(block =>
                    (
                        block.BlockerId == connection.UserLowId &&
                        block.BlockedId == connection.UserHighId
                    ) ||
                    (
                        block.BlockerId == connection.UserHighId &&
                        block.BlockedId == connection.UserLowId
                    )),
                Context.ConnectionAborted);

        if (!allowed)
        {
            throw new HubException("ACCESS_DENIED");
        }
    }

    private static string UserGroup(Guid actorId) =>
        $"connectme:user:{actorId:N}";

    private static string ConversationGroup(Guid conversationId) =>
        $"connectme:conversation:{conversationId:N}";

    public override async Task OnConnectedAsync()
    {
        try
        {
            var actorId = await RequireActorAsync();

            var familyId = Guid.ParseExact(
                Context.User!.FindFirst("sid")!.Value,
                "D");

            var expiry = long.Parse(
                Context.User.FindFirst("exp")!.Value,
                System.Globalization.CultureInfo.InvariantCulture);

            if (!Registry.Register(
                new ConnectMeSignalRSession(
                    Context.ConnectionId,
                    actorId,
                    familyId,
                    expiry)))
            {
                throw new HubException("ACCESS_DENIED");
            }

            try
            {
                await Groups.AddToGroupAsync(
                    Context.ConnectionId,
                    UserGroup(actorId),
                    Context.ConnectionAborted);
            }
            catch
            {
                Registry.Remove(Context.ConnectionId);
                throw;
            }

            await base.OnConnectedAsync();
        }
        catch
        {
            Context.Abort();
            throw new HubException("ACCESS_DENIED");
        }
    }

    public async Task JoinConversation(Guid conversationId)
    {
        try
        {
            var actorId = await RequireActorAsync();

            await RequireConversationAsync(
                actorId, conversationId);

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                ConversationGroup(conversationId),
                Context.ConnectionAborted);

            try
            {
                await RequireActorAsync();

                await RequireConversationAsync(
                    actorId, conversationId);

                if (!Registry.TrySubscribe(
                        Context.ConnectionId,
                        actorId,
                        conversationId))
                {
                    throw new HubException("ACCESS_DENIED");
                }
            }
            catch
            {
                await Groups.RemoveFromGroupAsync(
                    Context.ConnectionId,
                    ConversationGroup(conversationId));

                throw;
            }
        }
        catch
        {
            throw new HubException("ACCESS_DENIED");
        }
    }

    public override async Task OnDisconnectedAsync(
        Exception? exception)
    {
        _services.GetService<ConnectMeSignalRRegistry>()
            ?.Remove(Context.ConnectionId);

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Follow a helper who is on the way. Only the assigned helper and the requester of a live
    /// assignment may join; the group receives the content-free event HelpMeTrackingChanged
    /// and reads the position over REST.
    /// </summary>
    public async Task JoinHelpTracking(Guid assignmentId)
    {
        try
        {
            var actorId = await RequireActorAsync();
            var tracking = _services.GetRequiredService<
                Solo_Mate_backend.Services.HelpMe.Tracking.IHelpTrackingService>();

            if (!await tracking.CanFollowAsync(
                    actorId, assignmentId, Context.ConnectionAborted))
            {
                throw new HubException("ACCESS_DENIED");
            }

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                Solo_Mate_backend.Services.HelpMe.Tracking.HelpTrackingService.Group(assignmentId),
                Context.ConnectionAborted);
        }
        catch
        {
            throw new HubException("ACCESS_DENIED");
        }
    }

    public async Task LeaveHelpTracking(Guid assignmentId)
    {
        await Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            Solo_Mate_backend.Services.HelpMe.Tracking.HelpTrackingService.Group(assignmentId));
    }

    public async Task LeaveConversation(Guid conversationId)
    {
        Registry.Unsubscribe(
            Context.ConnectionId,
            conversationId);

        await Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            ConversationGroup(conversationId));
    }

    public async Task<bool> VerifyConversation(Guid conversationId)
    {
        try
        {
            var actorId = await RequireActorAsync();

            await RequireConversationAsync(
                actorId, conversationId);

            return Registry.IsSubscribed(
                Context.ConnectionId,
                actorId,
                conversationId);
        }
        catch
        {
            _services.GetService<ConnectMeSignalRRegistry>()
                ?.Unsubscribe(
                    Context.ConnectionId,
                    conversationId);

            await Groups.RemoveFromGroupAsync(
                Context.ConnectionId,
                ConversationGroup(conversationId));

            return false;
        }
    }
}