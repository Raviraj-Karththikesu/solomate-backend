using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ConnectMe.Policies;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>The provider business behind the signed-in service provider account.</summary>
public sealed record ProviderChatOwner(Guid ProviderId, string BusinessName);

/// <summary>Returned to a traveler who opens a chat from a Local Lens service.</summary>
public sealed record ProviderChatStartDto(Guid ConnectionId, Guid ChatUserId, string DisplayName);

/// <summary>
/// Chat between travelers and service providers, built on the Connect Me chat the same
/// way as "Report and Support" (see SupportChatService).
///
/// Every provider business gets one hidden chat account: an ordinary traveler row that
/// cannot sign in (no password), is never discoverable, and carries the business name.
/// Travelers talk to it with the normal Connect Me chat (text, photos, PDFs, location),
/// so every chat safety rule applies unchanged. The provider web portal reads and
/// replies as that account through the provider chat endpoints. Created on first use,
/// so no migration is needed.
/// </summary>
public sealed class ProviderChatService(AppDbContext db)
{
    /// <summary>Every built-in system account (support, provider chat accounts) uses this domain.</summary>
    public const string SystemEmailDomain = "@solomate.local";

    public static string ChatEmail(Guid providerId) => $"provider-{providerId:N}{SystemEmailDomain}";

    /// <summary>The business owned by an active service provider account, or null.</summary>
    public Task<ProviderChatOwner?> GetOwnerAsync(Guid ownerUserId, CancellationToken ct) =>
        (from p in db.ProviderProfiles.AsNoTracking()
         join u in db.Users.AsNoTracking() on p.OwnerUserId equals u.UserId
         where p.OwnerUserId == ownerUserId && u.IsActive && u.Role == UserRole.ServiceProvider
         select new ProviderChatOwner(p.ProviderId, p.BusinessName))
        .FirstOrDefaultAsync(ct);

    /// <summary>The business chat account id, without creating it.</summary>
    public Task<Guid?> FindChatAccountAsync(Guid providerId, CancellationToken ct)
    {
        var email = ChatEmail(providerId);
        return db.Users.AsNoTracking()
            .Where(u => u.Email == email)
            .Select(u => (Guid?)u.UserId)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>Returns the business chat account, creating it and keeping its name current.</summary>
    public async Task<Guid> EnsureChatAccountAsync(Guid providerId, string businessName, CancellationToken ct)
    {
        var name = DisplayName(businessName);
        var email = ChatEmail(providerId);
        var existing = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (existing is not null)
        {
            var profile = await db.Profiles.FirstOrDefaultAsync(p => p.UserId == existing.UserId, ct);
            if (existing.FullName != name || (profile is not null && profile.DisplayName != name))
            {
                existing.FullName = name;
                if (profile is not null)
                {
                    profile.DisplayName = name;
                    profile.UpdatedAtUtc = DateTimeOffset.UtcNow;
                }

                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateException)
                {
                    // A rename racing another request is harmless; the next call retries it.
                }
            }

            db.ChangeTracker.Clear();
            return existing.UserId;
        }

        var now = DateTimeOffset.UtcNow;
        var user = new User
        {
            FullName = name,
            Email = email,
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
            DisplayName = name,
            CountryCode = "LK",
            Bio = "Local Lens service provider. Ask about bookings, prices and details here.",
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
            db.ChangeTracker.Clear();
            return user.UserId;
        }
        catch (DbUpdateException)
        {
            // Another request created it at the same time.
            db.ChangeTracker.Clear();
            return await db.Users.AsNoTracking()
                .Where(u => u.Email == email)
                .Select(u => u.UserId)
                .FirstAsync(ct);
        }
    }

    /// <summary>
    /// Opens (or reopens) the conversation between a traveler and the business behind a
    /// visible Local Lens service. Null when the service is not visible.
    /// </summary>
    public async Task<ProviderChatStartDto?> StartFromListingAsync(Guid travelerId, Guid listingId, CancellationToken ct)
    {
        var target = await (
                from l in db.ProviderListings.AsNoTracking()
                join p in db.ProviderProfiles.AsNoTracking() on l.ProviderId equals p.ProviderId
                join c in db.ServiceCategories.AsNoTracking() on l.CategoryId equals c.CategoryId
                join u in db.Users.AsNoTracking() on p.OwnerUserId equals u.UserId
                where l.ListingId == listingId &&
                      l.Status == "Published" &&
                      p.Status == "Approved" &&
                      c.IsActive &&
                      u.IsActive &&
                      u.Role == UserRole.ServiceProvider
                select new { p.ProviderId, p.BusinessName })
            .FirstOrDefaultAsync(ct);
        if (target is null)
        {
            return null;
        }

        var isTraveler = await db.Users.AsNoTracking().AnyAsync(
            u => u.UserId == travelerId && u.IsActive && u.Role == UserRole.Traveler &&
                 !u.Email.EndsWith(SystemEmailDomain), ct);
        if (!isTraveler)
        {
            throw new UnauthorizedAccessException();
        }

        var chatId = await EnsureChatAccountAsync(target.ProviderId, target.BusinessName, ct);
        if (chatId == travelerId)
        {
            throw new UnauthorizedAccessException();
        }

        var blocked = await db.Blocks.AsNoTracking().AnyAsync(
            b => (b.BlockerId == travelerId && b.BlockedId == chatId) ||
                 (b.BlockerId == chatId && b.BlockedId == travelerId), ct);
        if (blocked)
        {
            throw new UnauthorizedAccessException();
        }

        var connectionId = await EnsureConversationAsync(travelerId, chatId, ct);
        return new ProviderChatStartDto(connectionId, chatId, DisplayName(target.BusinessName));
    }

    /// <summary>True when the conversation belongs to this business chat account.</summary>
    public Task<bool> OwnsConversationAsync(Guid chatUserId, Guid connectionId, CancellationToken ct) =>
        db.Connections.AsNoTracking().AnyAsync(
            c => c.ConnectionId == connectionId &&
                 (c.UserLowId == chatUserId || c.UserHighId == chatUserId), ct);

    /// <summary>
    /// For each conversation, the title of this provider's service the traveler first asked
    /// about (matched from the traveler's first text message), when there is one.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, string>> EnquiryTitlesAsync(
        Guid providerId, Guid chatUserId, IReadOnlyCollection<Guid> connectionIds, CancellationToken ct)
    {
        if (connectionIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var titles = await db.ProviderListings.AsNoTracking()
            .Where(l => l.ProviderId == providerId)
            .Select(l => l.Title)
            .ToListAsync(ct);
        if (titles.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var firstTexts = await db.Messages.AsNoTracking()
            .Where(m => connectionIds.Contains(m.ConnectionId) && m.SenderId != chatUserId &&
                        m.Kind == "Text" && m.Text != null && m.DeletedForEveryoneAt == null)
            .GroupBy(m => m.ConnectionId)
            .Select(g => g.OrderBy(m => m.Sequence).Select(m => new { m.ConnectionId, m.Text }).First())
            .ToListAsync(ct);

        var result = new Dictionary<Guid, string>();
        foreach (var first in firstTexts)
        {
            var match = titles
                .Where(t => !string.IsNullOrWhiteSpace(t) &&
                            first.Text!.Contains(t, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(t => t.Length)
                .FirstOrDefault();
            if (match is not null)
            {
                result[first.ConnectionId] = match;
            }
        }

        return result;
    }

    private async Task<Guid> EnsureConversationAsync(Guid travelerId, Guid chatId, CancellationToken ct)
    {
        var pair = CanonicalTravelerPair.Order(travelerId, chatId);
        var existing = await FindAsync(pair.UserLowId, pair.UserHighId, ct);
        if (existing is { Status: "Active" })
        {
            return existing.ConnectionId;
        }

        var now = DateTimeOffset.UtcNow;
        if (existing is not null)
        {
            // A disconnected provider chat is reopened rather than duplicated (blocks were checked above).
            db.Connections.Attach(existing);
            existing.Status = "Active";
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            return existing.ConnectionId;
        }

        var request = new ConnectionRequest
        {
            SenderId = travelerId,
            RecipientId = chatId,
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
            db.ChangeTracker.Clear();
            return connection.ConnectionId;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var created = await FindAsync(pair.UserLowId, pair.UserHighId, ct);
            return created?.ConnectionId ?? throw new InvalidOperationException("Provider chat is unavailable.");
        }
    }

    private Task<Connection?> FindAsync(Guid low, Guid high, CancellationToken ct) =>
        db.Connections.AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserLowId == low && c.UserHighId == high, ct);

    private static string DisplayName(string businessName)
    {
        var name = string.IsNullOrWhiteSpace(businessName) ? "Local service provider" : businessName.Trim();
        return name.Length > 100 ? name[..100] : name;
    }
}
