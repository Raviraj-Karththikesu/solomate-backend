using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.HelpMe.Responses;
using Solo_Mate_backend.Interfaces.Repositories.HelpMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Eligibility;
using Solo_Mate_backend.Services.HelpMe.Location;
using Solo_Mate_backend.Services.HelpMe.Workload;
using E = Solo_Mate_backend.Enums;
using L = Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Repositories.HelpMe;

// EF Core implementations of the original HelpMe snapshot contracts.
// Transitions use a single guarded UPDATE (status + row version) so the
// database decides the race; a false result means "lost the race / stale".

internal static class HelpMeSnapshots
{
    internal static HelpRequestSnapshot ToSnapshot(this HelpRequest r) => new()
    {
        RequestId = r.Id, RequesterUserId = r.RequesterUserId, CategoryCode = r.CategoryCode,
        Status = (L.HelpRequestStatus)r.Status, CreatedAt = r.CreatedAt, ExpiresAt = r.ExpiresAt,
        Version = HelpMeVersion.FromRowVersion(r.RowVersion)
    };

    internal static HelpOfferSnapshot ToSnapshot(this HelpOffer o) => new()
    {
        OfferId = o.Id, RequestId = o.HelpRequestId, HelperUserId = o.HelperUserId,
        Status = (L.HelpOfferStatus)o.Status, ExpiresAt = o.ExpiresAt,
        Version = HelpMeVersion.FromRowVersion(o.RowVersion)
    };

    internal static HelpAssignmentSnapshot ToSnapshot(this HelpAssignment a) => new()
    {
        AssignmentId = a.Id, RequestId = a.HelpRequestId, OfferId = a.HelpOfferId,
        HelperUserId = a.HelperUserId, Status = (L.AssignmentStatus)a.Status,
        Version = HelpMeVersion.FromRowVersion(a.RowVersion)
    };

    internal static bool IsActiveRequest(E.HelpRequestStatus s) =>
        s is E.HelpRequestStatus.Searching or E.HelpRequestStatus.WaitingAcceptance or
            E.HelpRequestStatus.Accepted or E.HelpRequestStatus.OnTheWay or E.HelpRequestStatus.Arrived;
}

public sealed class HelpRequestRepository(AppDbContext db) : IHelpRequestRepository
{
    public async Task<HelpRequestSnapshot?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken) =>
        (await db.HelpRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, cancellationToken))?.ToSnapshot();

    public async Task<IReadOnlyList<HelpRequestSnapshot>> GetByRequesterAsync(Guid requesterUserId, CancellationToken cancellationToken) =>
        (await db.HelpRequests.AsNoTracking().Where(x => x.RequesterUserId == requesterUserId)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(cancellationToken)).Select(x => x.ToSnapshot()).ToList();

    public Task<int> CountActiveRequestsAsync(Guid requesterUserId, CancellationToken cancellationToken) =>
        db.HelpRequests.CountAsync(x => x.RequesterUserId == requesterUserId &&
            (x.Status == E.HelpRequestStatus.Searching || x.Status == E.HelpRequestStatus.WaitingAcceptance ||
             x.Status == E.HelpRequestStatus.Accepted || x.Status == E.HelpRequestStatus.OnTheWay ||
             x.Status == E.HelpRequestStatus.Arrived), cancellationToken);

    public async Task<bool> TryTransitionAsync(Guid requestId, L.HelpRequestStatus expectedStatus,
        L.HelpRequestStatus nextStatus, string expectedVersion, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        // Cancelling active assistance is the approved cancellation path outside the forward lifecycle
        // (HelpCancellationPolicy); every other move must follow HelpRequestLifecyclePolicy.
        var allowed = L.HelpRequestLifecyclePolicy.CanTransition(expectedStatus, nextStatus) ||
                      // Helper withdrawal (back to Searching) is the other approved move out of an
                      // active assignment.
                      ((nextStatus == L.HelpRequestStatus.Cancelled || nextStatus == L.HelpRequestStatus.Searching) &&
                       L.HelpRequestLifecyclePolicy.RequiresCancellationApproval(expectedStatus));
        if (!allowed || !HelpMeVersion.TryToRowVersion(expectedVersion, out var version))
            return false;

        var expected = (E.HelpRequestStatus)expectedStatus;
        var next = (E.HelpRequestStatus)nextStatus;
        var query = db.HelpRequests.Where(x => x.Id == requestId && x.Status == expected && x.RowVersion == version);
        var terminal = L.HelpRequestLifecyclePolicy.IsTerminal(nextStatus);

        int rows = next switch
        {
            E.HelpRequestStatus.Completed => await query.ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, next).SetProperty(x => x.UpdatedAt, occurredAt)
                .SetProperty(x => x.CompletedAt, occurredAt).SetProperty(x => x.IsLocationSharingActive, false), cancellationToken),
            E.HelpRequestStatus.Cancelled => await query.ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, next).SetProperty(x => x.UpdatedAt, occurredAt)
                .SetProperty(x => x.CancelledAt, occurredAt).SetProperty(x => x.IsLocationSharingActive, false), cancellationToken),
            E.HelpRequestStatus.Searching => await query.ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, next).SetProperty(x => x.UpdatedAt, occurredAt)
                .SetProperty(x => x.IsLocationSharingActive, false), cancellationToken),
            _ when terminal => await query.ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, next).SetProperty(x => x.UpdatedAt, occurredAt)
                .SetProperty(x => x.IsLocationSharingActive, false), cancellationToken),
            _ => await query.ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, next).SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken)
        };
        return rows == 1;
    }
}

public sealed class HelpOfferRepository(AppDbContext db) : IHelpOfferRepository
{
    public async Task<HelpOfferSnapshot?> GetByIdAsync(Guid offerId, CancellationToken cancellationToken) =>
        (await db.HelpOffers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == offerId, cancellationToken))?.ToSnapshot();

    public async Task<IReadOnlyList<HelpOfferSnapshot>> GetPendingByHelperAsync(Guid helperUserId, CancellationToken cancellationToken) =>
        (await db.HelpOffers.AsNoTracking().Where(x => x.HelperUserId == helperUserId && x.Status == E.HelpOfferStatus.Pending)
            .OrderBy(x => x.ExpiresAt).ToListAsync(cancellationToken)).Select(x => x.ToSnapshot()).ToList();

    public async Task<IReadOnlyList<HelpOfferSnapshot>> GetByRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        (await db.HelpOffers.AsNoTracking().Where(x => x.HelpRequestId == requestId)
            .OrderBy(x => x.CreatedAt).ToListAsync(cancellationToken)).Select(x => x.ToSnapshot()).ToList();

    public async Task<bool> TryTransitionAsync(Guid offerId, L.HelpOfferStatus expectedStatus, L.HelpOfferStatus nextStatus,
        string expectedVersion, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        if (!L.HelpOfferLifecyclePolicy.CanTransition(expectedStatus, nextStatus) ||
            !HelpMeVersion.TryToRowVersion(expectedVersion, out var version))
            return false;

        var expected = (E.HelpOfferStatus)expectedStatus;
        var next = (E.HelpOfferStatus)nextStatus;
        var query = db.HelpOffers.Where(x => x.Id == offerId && x.Status == expected && x.RowVersion == version);

        // Accepted/Declined record a response time; acceptance must precede expiry (CK_HelpOffers_AcceptanceDeadline).
        if (next is E.HelpOfferStatus.Accepted or E.HelpOfferStatus.Declined)
        {
            if (next == E.HelpOfferStatus.Accepted) query = query.Where(x => x.ExpiresAt > occurredAt);
            return await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, next)
                .SetProperty(x => x.RespondedAt, occurredAt).SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken) == 1;
        }

        return await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, next)
            .SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken) == 1;
    }

    public Task<int> WithdrawPendingByRequestAsync(Guid requestId, DateTimeOffset occurredAt, CancellationToken cancellationToken) =>
        db.HelpOffers.Where(x => x.HelpRequestId == requestId && x.Status == E.HelpOfferStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, E.HelpOfferStatus.Withdrawn)
                .SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken);

    public Task<int> WithdrawPendingByHelperAsync(Guid helperUserId, DateTimeOffset occurredAt, CancellationToken cancellationToken) =>
        db.HelpOffers.Where(x => x.HelperUserId == helperUserId && x.Status == E.HelpOfferStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, E.HelpOfferStatus.Withdrawn)
                .SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken);
}

public sealed class HelpAssignmentRepository(AppDbContext db) : IHelpAssignmentRepository
{
    public async Task<HelpAssignmentSnapshot?> GetByIdAsync(Guid assignmentId, CancellationToken cancellationToken) =>
        (await db.HelpAssignments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == assignmentId, cancellationToken))?.ToSnapshot();

    /// <summary>
    /// The assignment that currently holds the request (live or completed). Cancelled assignments are
    /// history, so a request whose helper withdrew has none and can be accepted again.
    /// </summary>
    public async Task<HelpAssignmentSnapshot?> GetByRequestIdAsync(Guid requestId, CancellationToken cancellationToken) =>
        (await db.HelpAssignments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.HelpRequestId == requestId && x.Status != E.AssignmentStatus.Cancelled, cancellationToken))?.ToSnapshot();

    public async Task<IReadOnlyList<Guid>> ListActiveIdsByHelperAsync(Guid helperUserId, CancellationToken cancellationToken) =>
        await db.HelpAssignments.AsNoTracking()
            .Where(x => x.HelperUserId == helperUserId &&
                (x.Status == E.AssignmentStatus.Assigned || x.Status == E.AssignmentStatus.OnTheWay ||
                 x.Status == E.AssignmentStatus.Arrived))
            .OrderByDescending(x => x.AssignedAt)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

    public Task<int> CountActiveByHelperAsync(Guid helperUserId, CancellationToken cancellationToken) =>
        db.HelpAssignments.CountAsync(x => x.HelperUserId == helperUserId &&
            (x.Status == E.AssignmentStatus.Assigned || x.Status == E.AssignmentStatus.OnTheWay ||
             x.Status == E.AssignmentStatus.Arrived), cancellationToken);

    public async Task<bool> TryTransitionAsync(Guid assignmentId, L.AssignmentStatus expectedStatus, L.AssignmentStatus nextStatus,
        string expectedVersion, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        // Cancellation is an approved path outside the forward lifecycle.
        var allowed = nextStatus == L.AssignmentStatus.Cancelled
            ? L.AssignmentLifecyclePolicy.RequiresCancellationApproval(expectedStatus)
            : L.AssignmentLifecyclePolicy.CanTransition(expectedStatus, nextStatus);
        if (!allowed || !HelpMeVersion.TryToRowVersion(expectedVersion, out var version)) return false;

        var expected = (E.AssignmentStatus)expectedStatus;
        var next = (E.AssignmentStatus)nextStatus;
        var query = db.HelpAssignments.Where(x => x.Id == assignmentId && x.Status == expected && x.RowVersion == version);

        int rows = next switch
        {
            E.AssignmentStatus.OnTheWay => await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, next)
                .SetProperty(x => x.OnTheWayAt, occurredAt).SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken),
            E.AssignmentStatus.Arrived => await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, next)
                .SetProperty(x => x.ArrivedAt, occurredAt).SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken),
            E.AssignmentStatus.Completed => await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, next)
                .SetProperty(x => x.CompletedAt, occurredAt).SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken),
            E.AssignmentStatus.Cancelled => await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, next)
                .SetProperty(x => x.CancelledAt, occurredAt).SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken),
            _ => 0
        };
        return rows == 1;
    }
}

public sealed class HelperAvailabilityRepository(AppDbContext db) : IHelperAvailabilityRepository
{
    public async Task<HelperAvailabilitySnapshot?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var mode = await db.UserPreferences.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => (bool?)x.HelpingModeEnabled).SingleOrDefaultAsync(cancellationToken) ?? false;
        var row = await db.HelperAvailabilities.AsNoTracking().SingleOrDefaultAsync(x => x.HelperUserId == userId, cancellationToken);
        return new HelperAvailabilitySnapshot
        {
            UserId = userId, HelpingModeEnabled = mode, IsAvailable = row?.IsAvailable ?? false,
            LastAvailabilityAt = row?.LastAvailabilityAt,
            Version = row is null ? HelpMeVersion.Initial : HelpMeVersion.FromRowVersion(row.RowVersion)
        };
    }

    public async Task<bool> TrySetAvailabilityAsync(Guid userId, bool isAvailable, string expectedVersion,
        DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        if (!HelpMeVersion.TryToRowVersion(expectedVersion, out var version)) return false;
        var query = db.HelperAvailabilities.Where(x => x.HelperUserId == userId && x.RowVersion == version);
        // Going unavailable clears the location snapshot (CK_HelperAvailabilities_LocationSnapshot allows all-null).
        return (isAvailable
            ? await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsAvailable, true)
                .SetProperty(x => x.LastAvailabilityAt, occurredAt).SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken)
            : await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsAvailable, false)
                .SetProperty(x => x.Latitude, (decimal?)null).SetProperty(x => x.Longitude, (decimal?)null)
                .SetProperty(x => x.LocationCapturedAt, (DateTimeOffset?)null)
                .SetProperty(x => x.LastAvailabilityAt, occurredAt).SetProperty(x => x.UpdatedAt, occurredAt), cancellationToken)) == 1;
    }
}

public sealed class HelpStatusHistoryRepository(AppDbContext db) : IHelpStatusHistoryRepository
{
    public Task AppendAsync(HelpStatusTransition transition, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transition);
        db.HelpStatusHistories.Add(new HelpStatusHistory
        {
            HelpRequestId = transition.RequestId, ActorUserId = transition.ActorUserId,
            PreviousRequestStatus = (E.HelpRequestStatus?)transition.FromStatus,
            NewRequestStatus = (E.HelpRequestStatus)transition.ToStatus,
            ActionCode = "REQUEST_" + transition.ToStatus.ToString().ToUpperInvariant(),
            OccurredAt = transition.OccurredAt
        });
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<HelpStatusTransition>> GetByRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        (await db.HelpStatusHistories.AsNoTracking().Where(x => x.HelpRequestId == requestId)
            .OrderBy(x => x.OccurredAt).ToListAsync(cancellationToken))
        .Select(x => new HelpStatusTransition
        {
            RequestId = x.HelpRequestId, ActorUserId = x.ActorUserId,
            FromStatus = (L.HelpRequestStatus?)x.PreviousRequestStatus,
            ToStatus = (L.HelpRequestStatus)x.NewRequestStatus, OccurredAt = x.OccurredAt
        }).ToList();
}

public sealed class HelpFeedbackRepository(AppDbContext db) : IHelpFeedbackRepository
{
    public Task<HelpFeedbackSnapshot?> GetByRequestIdAsync(Guid requestId, CancellationToken cancellationToken) =>
        db.HelpFeedbacks.AsNoTracking().Where(x => x.HelpRequestId == requestId)
            .Select(x => new HelpFeedbackSnapshot
            {
                FeedbackId = x.Id, RequestId = x.HelpRequestId, RaterUserId = x.RaterUserId,
                HelperUserId = x.HelperUserId, Stars = x.Stars, Comment = x.Comment, CreatedAt = x.CreatedAt
            }).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> ExistsAsync(Guid requestId, CancellationToken cancellationToken) =>
        db.HelpFeedbacks.AnyAsync(x => x.HelpRequestId == requestId, cancellationToken);

    public Task AddAsync(HelpFeedbackSnapshot feedback, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(feedback);
        db.HelpFeedbacks.Add(new HelpFeedback
        {
            Id = feedback.FeedbackId, HelpRequestId = feedback.RequestId, RaterUserId = feedback.RaterUserId,
            HelperUserId = feedback.HelperUserId, Stars = feedback.Stars, Comment = feedback.Comment,
            CreatedAt = feedback.CreatedAt
        });
        return Task.CompletedTask;
    }
}

public sealed class HelperEligibilityRepository(AppDbContext db) : IHelperEligibilityRepository
{
    public async Task<HelperEligibilityContext?> GetEligibilityContextAsync(Guid requestId, Guid helperUserId, CancellationToken cancellationToken) =>
        (await LoadAsync(requestId, helperUserId, cancellationToken)).SingleOrDefault();

    public async Task<IReadOnlyList<HelperEligibilityContext>> GetDiscoveryCandidatesAsync(Guid requestId, CancellationToken cancellationToken) =>
        await LoadAsync(requestId, null, cancellationToken);

    private async Task<IReadOnlyList<HelperEligibilityContext>> LoadAsync(Guid requestId, Guid? helperUserId, CancellationToken ct)
    {
        var request = await db.HelpRequests.AsNoTracking().Where(x => x.Id == requestId)
            .Select(x => new { x.RequesterUserId, x.CategoryCode, x.Latitude, x.Longitude }).SingleOrDefaultAsync(ct);
        if (request is null) return Array.Empty<HelperEligibilityContext>();

        // Coarse SQL pre-filter (opted-in and available); the approved policy makes the final decision.
        var query = db.HelperAvailabilities.AsNoTracking()
            .Where(a => a.HelperUserId != request.RequesterUserId);
        if (helperUserId.HasValue) query = query.Where(a => a.HelperUserId == helperUserId.Value);
        else query = query.Where(a => a.IsAvailable &&
            db.UserPreferences.Any(p => p.UserId == a.HelperUserId && p.HelpingModeEnabled));

        var rows = await query.Select(a => new
        {
            a.HelperUserId, a.IsAvailable, a.Latitude, a.Longitude, a.LocationCapturedAt, a.LocationSharingConsent,
            Availability = a.LastHeartbeatAt ?? a.LastAvailabilityAt,
            User = db.Users.Where(u => u.UserId == a.HelperUserId).Select(u => new { u.Role, u.IsActive }).FirstOrDefault(),
            Mode = db.UserPreferences.Any(p => p.UserId == a.HelperUserId && p.HelpingModeEnabled),
            Restricted = db.AccountRestrictions.Any(r => r.UserId == a.HelperUserId && r.EndedAt == null),
            Blocked = db.Blocks.Any(b => (b.BlockerId == a.HelperUserId && b.BlockedId == request.RequesterUserId) ||
                                         (b.BlockerId == request.RequesterUserId && b.BlockedId == a.HelperUserId)),
            Skill = db.HelperSkills.Any(s => s.HelperUserId == a.HelperUserId && s.CategoryCode == request.CategoryCode),
            Busy = db.HelpAssignments.Count(h => h.HelperUserId == a.HelperUserId &&
                (h.Status == E.AssignmentStatus.Assigned || h.Status == E.AssignmentStatus.OnTheWay ||
                 h.Status == E.AssignmentStatus.Arrived)),
            Push = db.NotificationPreferences.Any(n => n.UserId == a.HelperUserId && n.PushEnabled && n.HelpMePush)
        }).ToListAsync(ct);

        return rows.Where(r => r.User is not null).Select(r =>
        {
            double? distance = null;
            if (request.Latitude.HasValue && request.Longitude.HasValue && r.Latitude.HasValue && r.Longitude.HasValue)
                distance = HaversineDistanceCalculator.CalculateDistanceKm(
                    new GeoCoordinate((double)request.Latitude.Value, (double)request.Longitude.Value),
                    new GeoCoordinate((double)r.Latitude.Value, (double)r.Longitude.Value));
            return new HelperEligibilityContext
            {
                RequesterUserId = request.RequesterUserId, HelperUserId = r.HelperUserId,
                IsTraveler = r.User!.Role == E.UserRole.Traveler, IsAccountActive = r.User.IsActive,
                HelpingModeEnabled = r.Mode, IsAvailable = r.IsAvailable, IsRestricted = r.Restricted,
                HasBlockRelationship = r.Blocked, MatchesRequestedCategory = r.Skill,
                HasLocationConsent = r.LocationSharingConsent, LastLocationAt = r.LocationCapturedAt,
                LastAvailabilityAt = r.Availability, HasAvailableCapacity = HelpWorkloadPolicy.HasAvailableHelperCapacity(r.Busy),
                DistanceKm = distance, HasPushNotificationConsent = r.Push
            };
        }).ToList();
    }
}

/// <summary>
/// Emergency directory: no approved persistence exists. The HelpMe spec
/// requires officially verified numbers; returning invented data is not
/// permitted, so this repository fails closed until the Project Lead
/// approves the EmergencyContact entity and its data owner.
/// </summary>
public sealed class UnavailableHelpEmergencyDirectoryRepository : IHelpEmergencyDirectoryRepository
{
    public Task<IReadOnlyList<EmergencyContactResponseDto>> GetVerifiedActiveContactsAsync(
        string countryCode, CancellationToken cancellationToken) =>
        throw new HelpMeDirectoryUnavailableException();
}

public sealed class HelpMeDirectoryUnavailableException : Exception
{
    public HelpMeDirectoryUnavailableException() : base("Verified emergency directory is not configured.") { }
}
