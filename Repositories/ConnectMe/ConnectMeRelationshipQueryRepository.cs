using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Actor-scoped relationship projections.
///
/// Public display names originate exclusively from Profile.
/// Private account names and internal media keys are not exposed.
///
/// Historical relationships are preserved.
/// Runtime registration is intentionally deferred.
/// </summary>
public sealed class ConnectMeRelationshipQueryRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeCoreRepository _core;

    public ConnectMeRelationshipQueryRepository(
        AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _core = new ConnectMeCoreRepository(db);
    }

    private async Task EnsureActiveTravelerAsync(
        Guid actorId,
        CancellationToken cancellationToken)
    {
        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        if (!await _core.IsActiveTravelerAsync(
                actorId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }
    }

    public async Task<IReadOnlyList<ConnectionRequestResponseDto>>
        GetConnectionRequestsAsync(
            Guid actorId,
            CancellationToken cancellationToken = default)
    {
        await EnsureActiveTravelerAsync(
            actorId, cancellationToken);

        var rows = await _db.ConnectionRequests
            .AsNoTracking()
            .Where(request =>
                (request.SenderId == actorId ||
                 request.RecipientId == actorId) &&

                _db.Users.Any(user =>
                    user.UserId == actorId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&
                    !_db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)))
            .OrderByDescending(request => request.CreatedAt)
            .ThenByDescending(request => request.RequestId)
            .Select(request => new
            {
                request.RequestId,
                request.SenderId,
                request.RecipientId,
                request.Status,
                request.CreatedAt,
                request.RespondedAt,
                request.RowVersion,

                SenderName = _db.Profiles
                    .Where(profile =>
                        profile.UserId == request.SenderId)
                    .Select(profile => profile.DisplayName)
                    .FirstOrDefault(),

                RecipientName = _db.Profiles
                    .Where(profile =>
                        profile.UserId == request.RecipientId)
                    .Select(profile => profile.DisplayName)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return rows.Select(row =>
            new ConnectionRequestResponseDto
            {
                RequestId = row.RequestId,
                SenderId = row.SenderId,
                RecipientId = row.RecipientId,
                SenderName = row.SenderName ?? string.Empty,
                RecipientName = row.RecipientName ?? string.Empty,
                Status = row.Status,
                CreatedAt = row.CreatedAt.UtcDateTime,
                RespondedAt = row.RespondedAt?.UtcDateTime,
                Version = row.RowVersion.ToArray()
            })
            .ToArray();
    }

    public async Task<IReadOnlyList<ConnectionResponseDto>>
        GetConnectionsAsync(
            Guid actorId,
            CancellationToken cancellationToken = default)
    {
        await EnsureActiveTravelerAsync(
            actorId, cancellationToken);

        var rows = await _db.Connections
            .AsNoTracking()
            .Where(connection =>
                (connection.UserLowId == actorId ||
                 connection.UserHighId == actorId) &&

                _db.Users.Any(user =>
                    user.UserId == actorId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&
                    !_db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)))
            .Select(connection => new
            {
                connection.ConnectionId,
                Status = _db.Blocks.Any(block =>
                    (block.BlockerId == connection.UserLowId &&
                     block.BlockedId == connection.UserHighId)
                    ||
                    (block.BlockerId == connection.UserHighId &&
                     block.BlockedId == connection.UserLowId))
                        ? "Blocked"
                        : connection.Status,
                connection.CreatedAt,

                TravelerId =
                    connection.UserLowId == actorId
                        ? connection.UserHighId
                        : connection.UserLowId
            })
            .OrderByDescending(connection => connection.CreatedAt)
            .ThenByDescending(connection => connection.ConnectionId)
            .Select(connection => new
            {
                connection.ConnectionId,
                connection.TravelerId,
                connection.Status,
                connection.CreatedAt,

                DisplayName = _db.Profiles
                    .Where(profile =>
                        profile.UserId == connection.TravelerId)
                    .Select(profile => profile.DisplayName)
                    .FirstOrDefault(),

                EmailVerified = _db.Users.Any(user =>
                    user.UserId == connection.TravelerId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&
                    user.IsEmailVerified)
            })
            .ToListAsync(cancellationToken);

        return rows.Select(row =>
            new ConnectionResponseDto
            {
                ConnectionId = row.ConnectionId,
                TravelerId = row.TravelerId,
                FullName = row.DisplayName ?? string.Empty,
                ProfileImageUrl = null,
                EmailVerified = row.EmailVerified,
                ConnectedAt = row.CreatedAt.UtcDateTime,
                Status = row.Status
            })
            .ToArray();
    }

    public async Task<IReadOnlyList<BlockedTravelerDto>>
        GetBlockedTravelersAsync(
            Guid actorId,
            CancellationToken cancellationToken = default)
    {
        await EnsureActiveTravelerAsync(
            actorId, cancellationToken);

        var rows = await _db.Blocks
            .AsNoTracking()
            .Where(block =>
                block.BlockerId == actorId &&

                _db.Users.Any(user =>
                    user.UserId == actorId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&
                    !_db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)))
            .OrderByDescending(block => block.CreatedAt)
            .ThenByDescending(block => block.BlockId)
            .Select(block => new
            {
                TravelerId = block.BlockedId,
                block.CreatedAt,

                DisplayName = _db.Profiles
                    .Where(profile =>
                        profile.UserId == block.BlockedId)
                    .Select(profile => profile.DisplayName)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return rows.Select(row =>
            new BlockedTravelerDto
            {
                TravelerId = row.TravelerId,
                FullName = row.DisplayName ?? string.Empty,
                ProfileImageUrl = null,
                BlockedAt = row.CreatedAt.UtcDateTime
            })
            .ToArray();
    }
}
