using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.Authentication;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Repositories;

public sealed class AdminAccountStatusRepository(AppDbContext db, IAuthUnitOfWork unit,
    IRefreshSessionRepository sessions, IAdminAccountAuditRepository audit, IAdminUserRepository users,
    AccountStatusPolicy policy, TimeProvider clock) : IAdminAccountStatusRepository
{
    public async Task<UserAdminDto?> ChangeAsync(Guid actor, Guid family, Guid targetId, UserStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (actor == targetId) throw new AdminRequestException(AdminFailure.Forbidden);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await unit.ExecuteInTransactionAsync(
                    ct => ChangeInTransactionAsync(actor, family, targetId, request, ct), cancellationToken);
            }
            catch (Exception error) when (error is DbUpdateConcurrencyException ||
                error.GetBaseException() is SqlException { Number: 1205 })
            {
                // The shared unit has rolled back and cleared tracking. Never refresh the client's version.
                if (attempt >= 3) throw new AdminRequestException(AdminFailure.Conflict);
                await Task.Delay(25 * (attempt + 1), cancellationToken);
            }
            catch (DbUpdateException error) when (AuthDatabaseConflictDetector.IsUniqueConstraintViolation(error))
            {
                throw new AdminRequestException(AdminFailure.Conflict);
            }
        }
    }

    private async Task<UserAdminDto?> ChangeInTransactionAsync(Guid actor, Guid family, Guid targetId,
        UserStatusRequest request, CancellationToken ct)
    {
        // Keep the live actor and its authorizing refresh session eligible through commit.
        var actors = db.Users.FromSqlInterpolated(
            $"SELECT * FROM dbo.Users WITH (HOLDLOCK) WHERE UserId = {actor}");
        var families = db.RefreshSessions.FromSqlInterpolated(
            $"SELECT * FROM dbo.RefreshSessions WITH (HOLDLOCK) WHERE UserId = {actor} AND TokenFamilyId = {family}");
        if (!await RefreshSessionRepository.EligibleSessions(actors, families, actor, family,
            UserRole.SystemAdministrator, clock.GetUtcNow().UtcDateTime).AnyAsync(ct))
            throw new AdminRequestException(AdminFailure.Forbidden);

        // Central login and refresh issue credentials only after a version-checked update of this same user.
        var target = await db.Users.FromSqlInterpolated(
            $"SELECT * FROM dbo.Users WITH (UPDLOCK, HOLDLOCK) WHERE UserId = {targetId}").SingleOrDefaultAsync(ct);
        if (target == null) return null;
        var open = await db.AccountRestrictions.SingleOrDefaultAsync(r => r.UserId == targetId && r.EndedAt == null, ct);
        policy.Validate(actor, target, request, open);

        var now = clock.GetUtcNow();
        var suspend = request.TargetStatus == "Restricted";
        AccountRestriction? restriction;
        if (suspend)
        {
            restriction = new AccountRestriction
            {
                UserId = targetId, AdminUserId = actor, Reason = request.Reason.Trim(), CreatedAt = now
            };
            db.AccountRestrictions.Add(restriction);
            foreach (var session in await sessions.GetUnrevokedByUserIdAsync(targetId, ct))
                session.RevokedAt = now.UtcDateTime;
        }
        else
        {
            restriction = open;
        }
        if (!suspend && restriction != null)
        {
            var proof = AccountStatusPolicy.SuspensionCorrelation(target, restriction);
            if (now < restriction.CreatedAt || !await audit.HasSuspensionAsync(restriction, proof, ct))
                throw new AdminRequestException(AdminFailure.Conflict);
            restriction.EndedAt = now;
            restriction.EndedByAdminUserId = actor;
            restriction.EndReason = request.Reason.Trim();
        }

        target.IsActive = !suspend;
        target.UpdatedAt = now.UtcDateTime;
        // Obtain the two generated rowversions within this transaction. The unit commits only after the audit save.
        await unit.SaveChangesAsync(ct);
        audit.Stage(new AdminAuditEvent
        {
            ActorUserId = actor, TargetId = targetId, TargetType = AccountStatusPolicy.UserTarget, CreatedAt = now,
            Action = suspend ? AccountStatusPolicy.Suspended : AccountStatusPolicy.Reactivated,
            CorrelationId = suspend ? AccountStatusPolicy.SuspensionCorrelation(target, restriction!)
                : (restriction?.RestrictionId ?? Guid.NewGuid()).ToString("N")
        });
        return await users.GetUserByIdAsync(targetId, ct)
            ?? throw new AdminRequestException(AdminFailure.Conflict);
    }
}
