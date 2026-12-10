using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Administration.Policies;

namespace Solo_Mate_backend.Services.Administration;

public sealed class AdminAuditService(IAdminAuditRepository repository) : IAdminAuditService
{
    internal const string ReportTarget = "Report";
    internal const string StartReview = "ReportReviewStarted";
    internal const string Resolve = "ReportResolved";
    internal const string Dismiss = "ReportDismissed";

    private static readonly HashSet<string> Actions = new(StringComparer.Ordinal) { StartReview, Resolve, Dismiss,
        "ProviderApproved", "ProviderRejected", "ProviderChangesRequested",
        "ListingApproved", "ListingRejected", "ListingChangesRequested",
        "ATTRACTION_CREATE", "ATTRACTION_UPDATE", "ATTRACTION_ACTIVATE", "ATTRACTION_DEACTIVATE", "ServiceCategoryCreated", "ServiceCategoryUpdated", "ServiceCategoryActivated", "ServiceCategoryDeactivated", AccountStatusPolicy.Suspended, AccountStatusPolicy.Reactivated, AdminAnnouncementService.AuditAction };
    private static readonly HashSet<string> Targets = new(StringComparer.Ordinal) { ReportTarget, "ProviderProfile", "ProviderListing", "ServiceCategory", "Attraction", AccountStatusPolicy.UserTarget, AdminAnnouncementService.AggregateType };

    public async Task<(IReadOnlyList<AuditEventDto> Items, int TotalCount)> GetAuditEventsAsync(
        ClaimsPrincipal principal, AdminAuditListQuery query, CancellationToken cancellationToken = default)
    {
        if (await AdminAuditAuthorizationPolicy.ResolveAuthorizedAdministratorAsync(principal, repository, cancellationToken) is null)
            throw new AdminRequestException(AdminFailure.Forbidden);
        if (AdminAuditQueryPolicy.Validate(query, Actions, Targets).Count != 0)
            throw new AdminRequestException(AdminFailure.InvalidInput);
        return await repository.GetAuditEventsAsync(query, cancellationToken);
    }
}
