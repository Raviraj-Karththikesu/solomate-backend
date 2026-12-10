using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services.ConnectMe.Support;

namespace Solo_Mate_backend.Services.Administration;

/// <summary>One thing that needs an administrator's attention.</summary>
public sealed class AdminNotificationDto
{
    /// <summary>Stable id so the admin site can tell items apart between polls.</summary>
    public string Key { get; init; } = string.Empty;

    /// <summary>help_request, report, provider_review, listing_review or support_message.</summary>
    public string Kind { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;
    public string? Detail { get; init; }
    public DateTimeOffset OccurredAt { get; init; }

    /// <summary>Admin-site path to open, e.g. /admin/reports/{id}.</summary>
    public string Link { get; init; } = string.Empty;

    /// <summary>An active help request that still has no helper.</summary>
    public bool Urgent { get; init; }
}

public interface IAdminNotificationService
{
    Task<IReadOnlyList<AdminNotificationDto>> ListAsync(
        ClaimsPrincipal principal, DateTimeOffset? since, CancellationToken ct);
}

/// <summary>
/// The admin site's notification feed, built from the existing tables' own
/// timestamps (nothing new is stored). Read-only; which items an administrator
/// has already seen is remembered by the admin site.
/// </summary>
public sealed class AdminNotificationService(AppDbContext db, IAdminAuditRepository eligibility)
    : IAdminNotificationService
{
    private const int MaxItems = 50;
    private static readonly TimeSpan Window = TimeSpan.FromDays(7);

    public async Task<IReadOnlyList<AdminNotificationDto>> ListAsync(
        ClaimsPrincipal principal, DateTimeOffset? since, CancellationToken ct)
    {
        var actor = await Policies.AdminAuditAuthorizationPolicy
            .ResolveAuthorizedAdministratorAsync(principal, eligibility, ct)
            ?? throw new AdminRequestException(AdminFailure.Forbidden);
        if (!await db.IsEligibleAsync(actor, ct))
        {
            throw new AdminRequestException(AdminFailure.Forbidden);
        }

        var now = DateTimeOffset.UtcNow;
        var cutoff = since is { } s && s > now - Window ? s : now - Window;
        var items = new List<AdminNotificationDto>();

        var active = AdminHelpService.ActiveStatuses;
        var help = await db.HelpRequests.AsNoTracking()
            .Where(r => r.CreatedAt >= cutoff)
            .OrderByDescending(r => r.CreatedAt)
            .Take(MaxItems)
            .Select(r => new
            {
                r.Id, r.CategoryCode, r.UrgencyCode, r.CreatedAt, r.LocationLabel,
                Open = active.Contains(r.Status),
                Assigned = db.HelpAssignments.Any(a => a.HelpRequestId == r.Id),
                Requester = db.Users.Where(u => u.UserId == r.RequesterUserId).Select(u => u.FullName).FirstOrDefault()
            })
            .ToListAsync(ct);
        items.AddRange(help.Select(r => new AdminNotificationDto
        {
            Key = $"help:{r.Id:N}",
            Kind = "help_request",
            Title = $"Help request: {Words(r.CategoryCode)} ({Words(r.UrgencyCode)})",
            Detail = string.Join(" · ", new[] { r.Requester, r.LocationLabel }.Where(x => !string.IsNullOrWhiteSpace(x))),
            OccurredAt = r.CreatedAt,
            Link = "/admin/help",
            Urgent = r.Open && !r.Assigned
        }));

        var reports = await db.Reports.AsNoTracking()
            .Where(r => r.CreatedAt >= cutoff)
            .OrderByDescending(r => r.CreatedAt)
            .Take(MaxItems)
            .Select(r => new { r.ReportId, r.Category, r.Origin, r.CreatedAt })
            .ToListAsync(ct);
        items.AddRange(reports.Select(r => new AdminNotificationDto
        {
            Key = $"report:{r.ReportId:N}",
            Kind = "report",
            Title = $"New report: {Words(r.Category)}",
            Detail = string.IsNullOrWhiteSpace(r.Origin) ? null : $"From {Words(r.Origin)}",
            OccurredAt = r.CreatedAt,
            Link = $"/admin/reports/{r.ReportId:D}"
        }));

        var providers = await db.ProviderProfiles.AsNoTracking()
            .Where(p => p.Status == "PendingReview" && (p.SubmittedAt ?? p.UpdatedAt) >= cutoff)
            .OrderByDescending(p => p.SubmittedAt ?? p.UpdatedAt)
            .Take(MaxItems)
            .Select(p => new { p.ProviderId, p.BusinessName, At = p.SubmittedAt ?? p.UpdatedAt })
            .ToListAsync(ct);
        items.AddRange(providers.Select(p => new AdminNotificationDto
        {
            Key = $"provider:{p.ProviderId:N}:{p.At.ToUnixTimeSeconds()}",
            Kind = "provider_review",
            Title = "Provider waiting for review",
            Detail = p.BusinessName,
            OccurredAt = p.At,
            Link = $"/admin/providers/{p.ProviderId:D}"
        }));

        var listings = await db.ProviderListings.AsNoTracking()
            .Where(l => l.Status == "PendingReview" && l.UpdatedAt >= cutoff)
            .OrderByDescending(l => l.UpdatedAt)
            .Take(MaxItems)
            .Select(l => new { l.ListingId, l.Title, l.UpdatedAt })
            .ToListAsync(ct);
        items.AddRange(listings.Select(l => new AdminNotificationDto
        {
            Key = $"listing:{l.ListingId:N}:{l.UpdatedAt.ToUnixTimeSeconds()}",
            Kind = "listing_review",
            Title = "Listing waiting for review",
            Detail = l.Title,
            OccurredAt = l.UpdatedAt,
            Link = "/admin/listings"
        }));

        // Support chat: the latest traveler message in each support conversation.
        // The support account is only looked up here, never created.
        var supportId = await db.Users.AsNoTracking()
            .Where(u => u.Email == SupportChatService.SupportEmail)
            .Select(u => (Guid?)u.UserId)
            .FirstOrDefaultAsync(ct);
        if (supportId is { } support)
        {
            var messages = await (
                    from message in db.Messages.AsNoTracking()
                    join connection in db.Connections.AsNoTracking() on message.ConnectionId equals connection.ConnectionId
                    where (connection.UserLowId == support || connection.UserHighId == support)
                          && message.SenderId != support
                          && message.DeletedForEveryoneAt == null
                          && message.SentAt >= cutoff
                    orderby message.SentAt descending
                    select new { message.MessageId, message.ConnectionId, message.SenderId, message.Text, message.SentAt })
                .Take(MaxItems * 4)
                .ToListAsync(ct);
            var latest = messages.GroupBy(m => m.ConnectionId).Select(g => g.First()).Take(MaxItems).ToList();
            var senders = latest.Select(m => m.SenderId).Distinct().ToArray();
            var names = await db.Users.AsNoTracking()
                .Where(u => senders.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);
            items.AddRange(latest.Select(m => new AdminNotificationDto
            {
                Key = $"support:{m.MessageId:N}",
                Kind = "support_message",
                Title = $"Support message from {names.GetValueOrDefault(m.SenderId) ?? "a traveler"}",
                Detail = Preview(m.Text),
                OccurredAt = m.SentAt,
                Link = "/admin/support"
            }));
        }

        return items
            .OrderByDescending(i => i.Urgent)
            .ThenByDescending(i => i.OccurredAt)
            .Take(MaxItems)
            .ToList();
    }

    private static string? Preview(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Length <= 120 ? text : text[..117] + "...";

    /// <summary>"MEDICAL_HELP" → "Medical help".</summary>
    internal static string Words(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return "Other";
        }

        var spaced = System.Text.RegularExpressions.Regex.Replace(code.Trim(), "([a-z])([A-Z])", "$1 $2")
            .Replace('_', ' ').Replace('-', ' ').ToLowerInvariant();

        return char.ToUpperInvariant(spaced[0]) + spaced[1..];
    }
}
