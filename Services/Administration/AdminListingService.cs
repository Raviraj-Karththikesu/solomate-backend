using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Administration.Policies;

namespace Solo_Mate_backend.Services.Administration;

public sealed class AdminListingService(IAdminListingRepository repository, IAdminAuditRepository eligibility) : IAdminListingService
{
    private async Task<Guid> ActorAsync(ClaimsPrincipal principal, CancellationToken ct) =>
        await AdminAuditAuthorizationPolicy.ResolveAuthorizedAdministratorAsync(principal, eligibility, ct)
            ?? throw new AdminRequestException(AdminFailure.Forbidden);

    public async Task<PagedResult<AdminListingDto>> ListAsync(ClaimsPrincipal principal, AdminListingQuery query, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, ct);
        if (!Validator.TryValidateObject(query, new ValidationContext(query), null, true)
            || ((long)query.Page - 1) * query.PageSize > int.MaxValue)
            throw new AdminRequestException(AdminFailure.InvalidInput);
        return await repository.ListAsync(actor, query, ct);
    }

    public async Task<AdminListingDto> ReviewAsync(ClaimsPrincipal principal, Guid id, AdminListingReviewRequest request, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, ct);
        if (!Validator.TryValidateObject(request, new ValidationContext(request), null, true))
            throw new AdminRequestException(AdminFailure.InvalidInput);
        return await repository.ReviewAsync(actor, id, request, ct) ?? throw new NotFoundException("Listing not found.");
    }

    public async Task<AdminListingDto> SetStatusAsync(ClaimsPrincipal principal, Guid id, AdminListingStatusRequest request, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, ct);
        if (!Validator.TryValidateObject(request, new ValidationContext(request), null, true) || string.IsNullOrWhiteSpace(request.Reason))
            throw new AdminRequestException(AdminFailure.InvalidInput);
        return await repository.SetStatusAsync(actor, id, request, ct) ?? throw new NotFoundException("Listing not found.");
    }

    public async Task<AdminListingDto> UpdateAsync(ClaimsPrincipal principal, Guid id, AdminListingUpdateRequest request, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, ct);
        if (!Validator.TryValidateObject(request, new ValidationContext(request), null, true))
            throw new AdminRequestException(AdminFailure.InvalidInput);
        return await repository.UpdateAsync(actor, id, request, ct) ?? throw new NotFoundException("Listing not found.");
    }

    public async Task<(string StorageKey, string MediaType)?> GetMediaAsync(ClaimsPrincipal principal, Guid id, Guid mediaId, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, ct);
        return await repository.GetMediaAsync(actor, id, mediaId, ct);
    }
}
