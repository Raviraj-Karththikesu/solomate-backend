using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Interfaces.Repositories.HelpMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.HelpMe.Idempotency;
using Solo_Mate_backend.Services.HelpMe.Transactions;
using E = Solo_Mate_backend.Enums;

namespace Solo_Mate_backend.Repositories.HelpMe;

public sealed class HelpMeLifecycleRepository(AppDbContext db) : IHelpMeLifecycleRepository
{
    // Displayed to the counterpart instead of a legal name when no profile exists.
    internal const string AnonymousDisplayName = "SoloMate traveler";

    public async Task<HelpMeActorRecord> GetActorAsync(Guid userId, CancellationToken cancellationToken)
    {
        var row = await db.Users.AsNoTracking().Where(u => u.UserId == userId)
            .Select(u => new
            {
                u.Role, u.IsActive,
                Restricted = db.AccountRestrictions.Any(r => r.UserId == userId && r.EndedAt == null)
            }).SingleOrDefaultAsync(cancellationToken);
        return row is null
            ? new HelpMeActorRecord(userId, false, false, false, false)
            : new HelpMeActorRecord(userId, true, row.Role == E.UserRole.Traveler, row.IsActive, row.Restricted);
    }

    public Task<bool> HasBlockRelationshipAsync(Guid firstUserId, Guid secondUserId, CancellationToken cancellationToken) =>
        db.Blocks.AnyAsync(b => (b.BlockerId == firstUserId && b.BlockedId == secondUserId) ||
                                (b.BlockerId == secondUserId && b.BlockedId == firstUserId), cancellationToken);

    public Task<HelpRequest?> FindRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        db.HelpRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken);

    public async Task<IReadOnlyList<HelpRequest>> GetRequestsByRequesterAsync(Guid requesterUserId, CancellationToken cancellationToken) =>
        await db.HelpRequests.AsNoTracking().Where(x => x.RequesterUserId == requesterUserId)
            .OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(cancellationToken);

    public Task<HelpAssignmentView?> FindAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken) =>
        AssignmentViews(db.HelpAssignments.Where(a => a.Id == assignmentId)).SingleOrDefaultAsync(cancellationToken);

    public Task<HelpAssignmentView?> FindAssignmentByRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        // The assignment holding the request if there is one, otherwise the most recent (cancelled) one.
        AssignmentViews(db.HelpAssignments.Where(a => a.HelpRequestId == requestId)
                .OrderBy(a => a.Status == E.AssignmentStatus.Cancelled ? 1 : 0)
                .ThenByDescending(a => a.AssignedAt))
            .FirstOrDefaultAsync(cancellationToken);

    // Filter first, project last: EF cannot translate predicates over a projected record.
    private IQueryable<HelpAssignmentView> AssignmentViews(IQueryable<HelpAssignment> source) =>
        from a in source.AsNoTracking()
        join r in db.HelpRequests.AsNoTracking() on a.HelpRequestId equals r.Id
        select new HelpAssignmentView(a, r.RequesterUserId,
            db.Profiles.Where(p => p.UserId == a.HelperUserId).Select(p => p.DisplayName).FirstOrDefault()
                ?? AnonymousDisplayName);

    public Task<HelpOfferView?> FindOfferAsync(Guid offerId, CancellationToken cancellationToken) =>
        (from o in db.HelpOffers.AsNoTracking()
         join r in db.HelpRequests.AsNoTracking() on o.HelpRequestId equals r.Id
         where o.Id == offerId
         select new HelpOfferView(o, r)).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<HelpOfferView>> GetPendingOffersForHelperAsync(Guid helperUserId, DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await (from o in db.HelpOffers.AsNoTracking()
               join r in db.HelpRequests.AsNoTracking() on o.HelpRequestId equals r.Id
               where o.HelperUserId == helperUserId && o.Status == E.HelpOfferStatus.Pending && o.ExpiresAt > now
               orderby o.ExpiresAt
               select new HelpOfferView(o, r)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<HelpStatusHistory>> GetHistoryAsync(Guid requestId, CancellationToken cancellationToken) =>
        await db.HelpStatusHistories.AsNoTracking().Where(x => x.HelpRequestId == requestId)
            .OrderBy(x => x.OccurredAt).ThenBy(x => x.NewRequestStatus).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetMatchingRequestIdsAsync(int maximum, CancellationToken cancellationToken) =>
        await db.HelpRequests.AsNoTracking()
            .Where(x => x.Status == E.HelpRequestStatus.Searching || x.Status == E.HelpRequestStatus.WaitingAcceptance)
            .OrderBy(x => x.CreatedAt).Select(x => x.Id).Take(maximum).ToListAsync(cancellationToken);

    public Task<int> CountPendingValidOffersAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.HelpOffers.CountAsync(x => x.HelpRequestId == requestId && x.Status == E.HelpOfferStatus.Pending &&
                                      x.ExpiresAt > now, cancellationToken);

    public Task<int> ExpirePendingOffersAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.HelpOffers.Where(x => x.HelpRequestId == requestId && x.Status == E.HelpOfferStatus.Pending && x.ExpiresAt <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, E.HelpOfferStatus.Expired)
                .SetProperty(x => x.UpdatedAt, now), cancellationToken);

    public async Task<bool> TrySetMatchingRoundAsync(Guid requestId, byte[] expectedRowVersion, int round,
        bool moveToWaitingAcceptance, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var query = db.HelpRequests.Where(x => x.Id == requestId && x.RowVersion == expectedRowVersion &&
            (x.Status == E.HelpRequestStatus.Searching || x.Status == E.HelpRequestStatus.WaitingAcceptance));
        var rows = moveToWaitingAcceptance
            ? await query.Where(x => x.Status == E.HelpRequestStatus.Searching).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.MatchingRound, round)
                .SetProperty(x => x.Status, E.HelpRequestStatus.WaitingAcceptance)
                .SetProperty(x => x.UpdatedAt, now), cancellationToken)
            : await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.MatchingRound, round)
                .SetProperty(x => x.UpdatedAt, now), cancellationToken);
        return rows == 1;
    }

    public async Task<HelpPreferenceRecord?> GetPreferenceAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.UserPreferences.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new HelpPreferenceRecord(x.HelpingModeEnabled, x.UpdatedAtUtc)).SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> TrySetHelpingModeAsync(Guid userId, bool enabled, DateTimeOffset expectedUpdatedAtUtc,
        DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.UserPreferences.Where(x => x.UserId == userId && x.UpdatedAtUtc == expectedUpdatedAtUtc)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.HelpingModeEnabled, enabled)
                .SetProperty(x => x.UpdatedAtUtc, now), cancellationToken) == 1;

    public Task<HelperAvailability?> FindAvailabilityAsync(Guid userId, CancellationToken cancellationToken) =>
        db.HelperAvailabilities.AsNoTracking().SingleOrDefaultAsync(x => x.HelperUserId == userId, cancellationToken);

    public async Task<bool> TryWriteAvailabilityAsync(HelperAvailability desired, byte[]? expectedRowVersion,
        CancellationToken cancellationToken)
    {
        if (expectedRowVersion is null)
        {
            if (await db.HelperAvailabilities.AnyAsync(x => x.HelperUserId == desired.HelperUserId, cancellationToken))
                return false;
            db.HelperAvailabilities.Add(desired);
            return true;
        }

        return await db.HelperAvailabilities
            .Where(x => x.HelperUserId == desired.HelperUserId && x.RowVersion == expectedRowVersion)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.IsAvailable, desired.IsAvailable)
                .SetProperty(x => x.Latitude, desired.Latitude)
                .SetProperty(x => x.Longitude, desired.Longitude)
                .SetProperty(x => x.LocationCapturedAt, desired.LocationCapturedAt)
                .SetProperty(x => x.LocationSharingConsent, desired.LocationSharingConsent)
                .SetProperty(x => x.LastAvailabilityAt, desired.LastAvailabilityAt)
                .SetProperty(x => x.LastHeartbeatAt, desired.LastHeartbeatAt)
                .SetProperty(x => x.UpdatedAt, desired.UpdatedAt), cancellationToken) == 1;
    }

    public async Task<IReadOnlyList<string>> GetHelperSkillsAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.HelperSkills.AsNoTracking().Where(x => x.HelperUserId == userId)
            .OrderBy(x => x.CategoryCode).Select(x => x.CategoryCode).ToListAsync(cancellationToken);

    public async Task ReplaceHelperSkillsAsync(Guid userId, IReadOnlyCollection<string> categoryCodes, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await db.HelperSkills.Where(x => x.HelperUserId == userId).ExecuteDeleteAsync(cancellationToken);
        foreach (var code in categoryCodes)
            db.HelperSkills.Add(new HelperSkill { HelperUserId = userId, CategoryCode = code, CreatedAt = now });
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken)
    {
        var names = await db.Profiles.AsNoTracking().Where(p => userIds.Contains(p.UserId))
            .Select(p => new { p.UserId, p.DisplayName }).ToListAsync(cancellationToken);
        var map = names.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.First().DisplayName);
        return userIds.Distinct().ToDictionary(id => id,
            id => map.TryGetValue(id, out var name) && !string.IsNullOrWhiteSpace(name) ? name : AnonymousDisplayName);
    }

    public void AddRequest(HelpRequest request) => db.HelpRequests.Add(request);
    public void AddOffer(HelpOffer offer) => db.HelpOffers.Add(offer);
    public void AddAssignment(HelpAssignment assignment) => db.HelpAssignments.Add(assignment);
    public void AddHistory(HelpStatusHistory history) => db.HelpStatusHistories.Add(history);
    public void StageOutboxEvent(OutboxEvent outboxEvent) => db.OutboxEvents.Add(outboxEvent);
}

public sealed class HelpIdempotencyRepository(AppDbContext db) : IHelpIdempotencyRepository
{
    public async Task<HelpIdempotencyRecord?> FindAsync(Guid actorUserId, string operationName, string idempotencyKey,
        CancellationToken cancellationToken)
    {
        var row = await db.IdempotencyOperations.AsNoTracking().SingleOrDefaultAsync(x =>
            x.ActorUserId == actorUserId && x.OperationName == operationName && x.IdempotencyKey == idempotencyKey,
            cancellationToken);
        return row is null ? null : new HelpIdempotencyRecord
        {
            ActorUserId = row.ActorUserId, OperationName = row.OperationName, IdempotencyKey = row.IdempotencyKey,
            PayloadFingerprint = Convert.ToHexString(row.RequestHash).ToLowerInvariant(),
            ResultResourceId = row.ResultResourceId, IsCommitted = true, RecordedAt = row.CreatedAt
        };
    }

    public void Add(HelpIdempotencyRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        db.IdempotencyOperations.Add(new IdempotencyOperation
        {
            ActorUserId = record.ActorUserId, OperationName = record.OperationName,
            IdempotencyKey = record.IdempotencyKey, RequestHash = Convert.FromHexString(record.PayloadFingerprint),
            ResultResourceId = record.ResultResourceId,
            ResultJson = System.Text.Json.JsonSerializer.Serialize(new { resourceId = record.ResultResourceId }),
            CreatedAt = record.RecordedAt
        });
    }
}

/// <summary>
/// One HelpMe operation = one serializable transaction. State changes,
/// history, idempotency records and outbox events share it. No automatic
/// retries (matching the approved Connect Me executor); a serialization
/// failure surfaces as a concurrency conflict.
/// </summary>
public sealed class HelpMeUnitOfWork(AppDbContext db) : IHelpMeUnitOfWork
{
    public async Task<HelpTransactionResult<TResult>> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<HelpTransactionResult<TResult>>> operation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();
        if (db.Database.CurrentTransaction is not null || System.Transactions.Transaction.Current is not null)
            throw new InvalidOperationException("Nested transaction ownership is not permitted.");
        if (db.Database.CreateExecutionStrategy().RetriesOnFailure)
            throw new InvalidOperationException("Automatic transaction retries are not approved.");

        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var result = await operation(cancellationToken);
            if (!result.ShouldCommit)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
                return result;
            }

            await db.SaveChangesAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await transaction.CommitAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return result;
        }
        catch
        {
            try { await transaction.RollbackAsync(CancellationToken.None); }
            catch (InvalidOperationException) { /* already completed */ }
            finally { db.ChangeTracker.Clear(); }
            throw;
        }
    }

    internal static bool IsSerializationFailure(Exception exception) =>
        Find<SqlException>(exception) is { } sql && sql.Errors.Cast<SqlError>().Any(e => e.Number is 1205 or 3960);

    internal static bool IsUniqueViolation(Exception exception) =>
        Find<SqlException>(exception) is { } sql && sql.Errors.Cast<SqlError>().Any(e => e.Number is 2601 or 2627);

    private static T? Find<T>(Exception? exception) where T : Exception
    {
        for (var current = exception; current is not null; current = current.InnerException)
            if (current is T match) return match;
        return null;
    }
}
