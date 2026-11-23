using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Administration.Policies;

namespace Solo_Mate_backend.Services.Administration;

public sealed class AdminCategoryService(
    IAdminCategoryRepository repository,
    IAdminAuditRepository eligibility) : IAdminCategoryService
{
    private async Task<Guid> AuthorizeAsync(
        ClaimsPrincipal principal, CancellationToken ct) =>
        await AdminAuditAuthorizationPolicy
            .ResolveAuthorizedAdministratorAsync(principal, eligibility, ct)
        ?? throw new AdminRequestException(AdminFailure.Forbidden);

    private static void Validate(object request)
    {
        if (!Validator.TryValidateObject(
            request, new ValidationContext(request), null, true))
            throw new AdminRequestException(AdminFailure.InvalidInput);
    }

    private static void ValidateId(Guid id)
    {
        if (id == Guid.Empty)
            throw new AdminRequestException(AdminFailure.InvalidInput);
    }

    public async Task<PagedResult<AdminCategoryDto>> ListAsync(
        ClaimsPrincipal principal, AdminCategoryQuery query, CancellationToken ct)
    {
        var actor = await AuthorizeAsync(principal, ct);
        Validate(query);

        if (((long)query.Page - 1) * query.PageSize > int.MaxValue)
            throw new AdminRequestException(AdminFailure.InvalidInput);

        return await repository.ListAsync(actor, query, ct);
    }

    public async Task<AdminCategoryDto> GetAsync(
        ClaimsPrincipal principal, Guid id, CancellationToken ct)
    {
        var actor = await AuthorizeAsync(principal, ct);
        ValidateId(id);

        return await repository.GetAsync(actor, id, ct)
            ?? throw new NotFoundException("Service category not found.");
    }

    public async Task<AdminCategoryDto> CreateAsync(
        ClaimsPrincipal principal, AdminCategoryCreateRequest request,
        CancellationToken ct)
    {
        var actor = await AuthorizeAsync(principal, ct);
        Validate(request);

        if (!AdminCategoryPolicy.IsValidName(request.Name) ||
            !AdminCategoryPolicy.IsValidSlug(request.Slug))
            throw new AdminRequestException(AdminFailure.InvalidInput);

        return await repository.CreateAsync(actor, request, ct);
    }

    public async Task<AdminCategoryDto> UpdateAsync(
        ClaimsPrincipal principal, Guid id, AdminCategoryUpdateRequest request,
        CancellationToken ct)
    {
        var actor = await AuthorizeAsync(principal, ct);
        ValidateId(id);
        Validate(request);

        if (!AdminCategoryPolicy.IsValidName(request.Name) ||
            !AdminCategoryPolicy.IsValidVersion(request.ExpectedVersion))
            throw new AdminRequestException(AdminFailure.InvalidInput);

        return await repository.UpdateAsync(actor, id, request, ct);
    }

    public async Task<AdminCategoryDto> SetStatusAsync(
        ClaimsPrincipal principal, Guid id, AdminCategoryStatusRequest request,
        CancellationToken ct)
    {
        var actor = await AuthorizeAsync(principal, ct);
        ValidateId(id);
        Validate(request);

        if (!request.IsActive.HasValue ||
            !AdminCategoryPolicy.IsValidVersion(request.ExpectedVersion))
            throw new AdminRequestException(AdminFailure.InvalidInput);

        return await repository.SetStatusAsync(actor, id, request, ct);
    }
}
