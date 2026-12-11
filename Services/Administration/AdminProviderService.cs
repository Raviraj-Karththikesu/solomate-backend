using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Administration.Policies;

namespace Solo_Mate_backend.Services.Administration;

public sealed class AdminProviderService(IAdminProviderRepository repository, IAdminAuditRepository eligibility) : IAdminProviderService
{
    private async Task<Guid> ActorAsync(ClaimsPrincipal principal, CancellationToken ct) =>
        await AdminAuditAuthorizationPolicy.ResolveAuthorizedAdministratorAsync(principal, eligibility, ct)
            ?? throw new AdminRequestException(AdminFailure.Forbidden);

    public async Task<PagedResult<AdminProviderDto>> ListAsync(ClaimsPrincipal principal, AdminProviderQuery query, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, ct);
        if (!Validator.TryValidateObject(query, new ValidationContext(query), null, true)
            || ((long)query.Page - 1) * query.PageSize > int.MaxValue)
            throw new AdminRequestException(AdminFailure.InvalidInput);
        return await repository.ListAsync(actor, query, ct);
    }

    public async Task<AdminProviderDto> GetAsync(ClaimsPrincipal principal, Guid id, CancellationToken ct) =>
        await repository.GetAsync(await ActorAsync(principal, ct), id, ct) ?? throw new NotFoundException("Provider not found.");

    public async Task<AdminProviderDto> SetStatusAsync(ClaimsPrincipal principal, Guid id, AdminProviderStatusRequest request, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, ct);
        if (!Validator.TryValidateObject(request, new ValidationContext(request), null, true) || string.IsNullOrWhiteSpace(request.Reason))
            throw new AdminRequestException(AdminFailure.InvalidInput);
        return await repository.SetStatusAsync(actor, id, request, ct) ?? throw new NotFoundException("Provider not found.");
    }

    public async Task<AdminProviderDto> ReviewAsync(ClaimsPrincipal principal, Guid id, AdminProviderReviewRequest request, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, ct);
        if (!Validator.TryValidateObject(request, new ValidationContext(request), null, true))
            throw new AdminRequestException(AdminFailure.InvalidInput);
        return await repository.ReviewAsync(actor, id, request, ct) ?? throw new NotFoundException("Provider not found.");
    }
}
