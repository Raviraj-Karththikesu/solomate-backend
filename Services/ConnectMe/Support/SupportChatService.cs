using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ConnectMe.Policies;

namespace Solo_Mate_backend.Services.ConnectMe.Support;

/// <summary>
/// "Report and Support" chat. Every traveler gets one Connect Me conversation with a
/// built-in support account, so the whole Connect Me chat (history, receipts, live
/// updates, attachments) works unchanged. Administrators answer from the admin
/// console, where the admin endpoints act as the support account.
///
/// The support account is an ordinary traveler row that cannot sign in (no password)
/// and is never discoverable. It is created on first use, so no migration is needed.
/// </summary>
public sealed class SupportChatService(AppDbContext db)
{
    public const string SupportEmail = "support@solomate.local";
    public const string SupportDisplayName = "SoloMate Support";

    /// <summary>Returns the support account id, creating the account if needed.</summary>
    public async Task<Guid> GetSupportAccountIdAsync(CancellationToken ct)
    {
        var existing = await db.Users.AsNoTracking()
            .Where(u => u.Email == SupportEmail)
            .Select(u => (Guid?)u.UserId)
            .FirstOrDefaultAsync(ct);
        if (existing is { } id)
        {
            return id;
        }

        var now = DateTimeOffset.UtcNow;
        var user = new User
        {
            FullName = SupportDisplayName,
            Email = SupportEmail,
            PasswordHash = null,
            Role = UserRole.Traveler,
            IsEmailVerified = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        db.Users.Add(user);
        db.Profiles.Add(new Profile
        {
            UserId = user.UserId,
            DisplayName = SupportDisplayName,
            CountryCode = "LK",
            Bio = "Report a problem or ask for help. The SoloMate team replies here.",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        });
        db.DiscoveryPreferences.Add(new DiscoveryPreference
        {
            UserId = user.UserId,
            DiscoveryEnabled = false,
            ShowOnlineStatus = false,
            NearMeEnabled = false,
            UpdatedAtUtc = now,
        });

        try
        {
            await db.SaveChangesAsync(ct);
            return user.UserId;
        }
        catch (DbUpdateException)
        {
            // Another request created it at the same time.
            db.ChangeTracker.Clear();
            return await db.Users.AsNoTracking()
                .Where(u => u.Email == SupportEmail)
                .Select(u => u.UserId)
                .FirstAsync(ct);
        }
    }

    /// <summary>
    /// Returns the traveler's support conversation, creating it (as an accepted
    /// Connect Me connection) the first time.
    /// </summary>
    public async Task<Guid> EnsureConversationAsync(Guid travelerId, CancellationToken ct)
    {
        var supportId = await GetSupportAccountIdAsync(ct);
        if (travelerId == supportId)
        {
            throw new UnauthorizedAccessException();
        }

        var isTraveler = await db.Users.AsNoTracking().AnyAsync(
            u => u.UserId == travelerId && u.IsActive && u.Role == UserRole.Traveler, ct);
        if (!isTraveler)
        {
            throw new UnauthorizedAccessException();
        }

        var pair = CanonicalTravelerPair.Order(travelerId, supportId);
        var active = await FindAsync(pair.UserLowId, pair.UserHighId, ct);
        if (active is { Status: "Active" })
        {
            return active.ConnectionId;
        }

        var now = DateTimeOffset.UtcNow;
        if (active is not null)
        {
            // A disconnected support chat is reopened rather than duplicated.
            db.Connections.Attach(active);
            active.Status = "Active";
            await db.SaveChangesAsync(ct);
            return active.ConnectionId;
        }

        var request = new ConnectionRequest
        {
            SenderId = travelerId,
            RecipientId = supportId,
            Status = "Accepted",
            CreatedAt = now,
            RespondedAt = now,
        };
        var connection = new Connection
        {
            UserLowId = pair.UserLowId,
            UserHighId = pair.UserHighId,
            AcceptedRequestId = request.RequestId,
            Status = "Active",
            CreatedAt = now,
        };
        db.ConnectionRequests.Add(request);
        db.Connections.Add(connection);
        try
        {
            await db.SaveChangesAsync(ct);
            return connection.ConnectionId;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var created = await FindAsync(pair.UserLowId, pair.UserHighId, ct);
            return created?.ConnectionId ?? throw new InvalidOperationException("Support chat is unavailable.");
        }
    }

    /// <summary>True when the connection is a support conversation.</summary>
    public async Task<bool> IsSupportConversationAsync(Guid connectionId, CancellationToken ct)
    {
        var supportId = await GetSupportAccountIdAsync(ct);
        return await db.Connections.AsNoTracking().AnyAsync(
            c => c.ConnectionId == connectionId &&
                 (c.UserLowId == supportId || c.UserHighId == supportId), ct);
    }

    private Task<Connection?> FindAsync(Guid low, Guid high, CancellationToken ct) =>
        db.Connections.AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserLowId == low && c.UserHighId == high, ct);
}
