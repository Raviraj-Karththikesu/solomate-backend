using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe.Transactions;

/// <summary>
/// Transactional directional block and unblock persistence.
///
/// Implements the approved Checkpoint D block representation.
/// Existing Connection status is never rewritten to Blocked.
///
/// Public service composition, HTTP registration, live
/// invalidation and historical-access corrections are
/// separate integration stages.
///
/// Actor identity must originate from authenticated
/// server context.
/// </summary>
public sealed class ConnectMeBlockLifecycleRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeTransactionExecutor _transaction;

    public ConnectMeBlockLifecycleRepository(
        AppDbContext db)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));

        _transaction =
            new ConnectMeTransactionExecutor(db);
    }

    private async Task RequireEligibleActorAsync(
        Guid actorId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        bool eligible = await _db.Users
            .AsNoTracking()
            .AnyAsync(user =>
                user.UserId == actorId &&
                user.IsActive &&
                user.Role == UserRole.Traveler &&

                !_db.AccountRestrictions.Any(restriction =>
                    restriction.UserId == actorId &&
                    restriction.EndedAt == null),

                cancellationToken);

        if (!eligible)
        {
            throw new UnauthorizedAccessException(
                "An eligible traveler account is required.");
        }
    }

    private async Task RequireTravelerTargetAsync(
        Guid travelerId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        ConnectMeValidator.ValidateId(
            travelerId, nameof(travelerId));

        // Target existence and traveler role are required.
        // Discovery visibility is not required to block
        // or unblock a traveler.
        //
        // A target's inactive or restricted account must
        // not automatically remove existing safety blocks.

        bool exists = await _db.Users
            .AsNoTracking()
            .AnyAsync(user =>
                user.UserId == travelerId &&
                user.Role == UserRole.Traveler,
                cancellationToken);

        if (!exists)
        {
            throw new ValidationException(
                "Traveler is unavailable.");
        }
    }

    internal async Task LockPairAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        var pair = CanonicalTravelerPair.Order(
            actorId, travelerId);

        string resource =
            "SoloMate.ConnectMe.BlockPair.v1:" +
            pair.UserLowId.ToString("D") + ":" +
            pair.UserHighId.ToString("D");

        // Serialize opposite-direction block/unblock
        // operations for the same canonical pair.
        //
        // This application lock is transaction-owned.
        // It is not a replacement for persisted block
        // predicates or SQL concurrency verification.

        await _db.Database.ExecuteSqlInterpolatedAsync(
            $@"
                DECLARE @LockResult int;

                EXEC @LockResult = sys.sp_getapplock
                    @Resource = {resource},
                    @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction',
                    @LockTimeout = 15000,
                    @DbPrincipal = 'public';

                IF @LockResult < 0
                BEGIN
                    THROW 51003,
                        'Block pair lock acquisition failed.',
                        1;
                END;",
            cancellationToken);
    }

    private async Task ValidatePairAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        ConnectMeValidator.ValidateDifferentUsers(
            actorId, travelerId);

        await LockPairAsync(
            actorId, travelerId, cancellationToken);

        await RequireEligibleActorAsync(
            actorId, cancellationToken);

        await RequireTravelerTargetAsync(
            travelerId, cancellationToken);
    }

    private Task<Block?> LoadDirectionalBlockAsync(
        Guid blockerId,
        Guid blockedId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        // Lock the directional index predicate even when
        // the record is absent.
        //
        // Parameters are bound by FromSqlInterpolated.

        return _db.Blocks
            .FromSqlInterpolated(
                $@"SELECT *
                   FROM [Blocks]
                       WITH (UPDLOCK, HOLDLOCK)
                   WHERE [BlockerId] = {blockerId}
                     AND [BlockedId] = {blockedId}")
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task CancelPendingRequestsAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        // Both directions are included.
        // Accepted, declined and previously cancelled
        // requests must remain untouched.

        var pending = await _db.ConnectionRequests
            .Where(request =>
                request.Status == "Pending" &&
                (
                    (request.SenderId == actorId &&
                     request.RecipientId == travelerId)
                    ||
                    (request.SenderId == travelerId &&
                     request.RecipientId == actorId)
                ))
            .AsTracking()
            .ToListAsync(cancellationToken);

        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (var request in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Preserve SQL request-state and response-time
            // constraints, including clock adjustments.
            ConnectMeValidator.ValidateVersion(
                request.RowVersion);

            request.Status = "Cancelled";

            request.RespondedAt =
                now >= request.CreatedAt
                    ? now
                    : request.CreatedAt.ToUniversalTime();

            // The loaded SQL rowversion remains the
            // original EF concurrency token.
        }
    }

    public async Task BlockTravelerAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateDifferentUsers(
            actorId, travelerId);

        await _transaction.ExecuteAsync(async ct =>
        {
            await ValidatePairAsync(
                actorId, travelerId, ct);

            var existing = await LoadDirectionalBlockAsync(
                actorId, travelerId, ct);

            if (existing is null)
            {
                _db.Blocks.Add(new Block
                {
                    BlockerId = actorId,
                    BlockedId = travelerId,
                    CreatedAt = DateTimeOffset.UtcNow
                });
            }

            // An equivalent repeated block preserves
            // the existing BlockId and CreatedAt.
            //
            // Pending requests are always reconciled
            // within the same transaction.

            await CancelPendingRequestsAsync(
                actorId, travelerId, ct);

            // No Connection status mutation.
            // No deletion of history or attachments.
            // No preference or receipt mutation.
            // No notification or live event publication.
            //
            // Existing request/message writers use
            // serializable transaction boundaries.
            // Cross-operation concurrency and rollback
            // must be verified against SQL Server.

            return true;

        }, cancellationToken);
    }

    public async Task UnblockTravelerAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateDifferentUsers(
            actorId, travelerId);

        await _transaction.ExecuteAsync(async ct =>
        {
            await ValidatePairAsync(
                actorId, travelerId, ct);

            var existing = await LoadDirectionalBlockAsync(
                actorId, travelerId, ct);

            if (existing is not null)
            {
                // Delete only the authenticated actor's
                // directional record.
                _db.Blocks.Remove(existing);
            }

            // Absent actor-owned block is a successful
            // equivalent no-op.
            //
            // Never remove an independent reverse block.
            // Never reactivate disconnected connections.
            // Never recreate connection requests.
            // Never restore hidden or cleared content.
            // Never publish an unblock notification.

            return true;

        }, cancellationToken);
    }
}
