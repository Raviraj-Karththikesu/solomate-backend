using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>One review update for a provider: an administrator's decision on their business or a listing.</summary>
public sealed record ProviderNotificationDto(
    Guid Id,
    string Kind,
    Guid TargetId,
    string Title,
    string Decision,
    string Message,
    DateTimeOffset CreatedAt);

/// <summary>
/// The provider's notification feed, built from the administrators' review decisions
/// (business profile and listings). Internal admin notes are never included.
/// </summary>
public sealed class ProviderNotificationService(ProviderNotificationRepository repository)
{
    public Task<IReadOnlyList<ProviderNotificationDto>> ListAsync(Guid ownerUserId, int take,
        CancellationToken cancellationToken) =>
        repository.ListAsync(ownerUserId, Math.Clamp(take, 1, 100), cancellationToken);
}

public sealed class ProviderNotificationRepository(AppDbContext context)
{
    public async Task<IReadOnlyList<ProviderNotificationDto>> ListAsync(Guid ownerUserId, int take,
        CancellationToken cancellationToken)
    {
        var provider = await (
                from p in context.ProviderProfiles.AsNoTracking()
                join u in context.Users.AsNoTracking() on p.OwnerUserId equals u.UserId
                where p.OwnerUserId == ownerUserId && u.IsActive && u.Role == UserRole.ServiceProvider
                select new { p.ProviderId, p.BusinessName })
            .FirstOrDefaultAsync(cancellationToken);
        if (provider is null) return Array.Empty<ProviderNotificationDto>();

        var profileDecisions = await context.ProviderReviewDecisions.AsNoTracking()
            .Where(d => d.ProviderId == provider.ProviderId)
            .OrderByDescending(d => d.CreatedAt)
            .Take(take)
            .Select(d => new { d.DecisionId, d.Decision, d.Reason, d.CreatedAt })
            .ToListAsync(cancellationToken);

        var listingDecisions = await (
                from d in context.ListingReviewDecisions.AsNoTracking()
                join l in context.ProviderListings.AsNoTracking() on d.ListingId equals l.ListingId
                where l.ProviderId == provider.ProviderId
                orderby d.CreatedAt descending
                select new { d.DecisionId, d.ListingId, l.Title, d.Decision, d.Reason, d.CreatedAt })
            .Take(take)
            .ToListAsync(cancellationToken);

        return profileDecisions
            .Select(d => new ProviderNotificationDto(d.DecisionId, "profile", provider.ProviderId,
                provider.BusinessName, d.Decision, Message("Your business profile", d.Decision, d.Reason), d.CreatedAt))
            .Concat(listingDecisions.Select(d => new ProviderNotificationDto(d.DecisionId, "listing", d.ListingId,
                d.Title, d.Decision, Message($"Your listing \"{d.Title}\"", d.Decision, d.Reason), d.CreatedAt)))
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .ToArray();
    }

    private static string Message(string subject, string decision, string reason)
    {
        var verb = decision.ToUpperInvariant() switch
        {
            var d when d.Contains("APPROV") || d.Contains("PUBLISH") => "was approved",
            var d when d.Contains("REJECT") => "was not approved",
            var d when d.Contains("CHANGE") || d.Contains("REVISION") => "needs changes",
            var d when d.Contains("SUSPEND") => "was suspended",
            _ => $"was reviewed ({decision})"
        };
        return string.IsNullOrWhiteSpace(reason) ? $"{subject} {verb}." : $"{subject} {verb}: {reason}";
    }
}
