
using System.Security.Claims;
using Solo_Mate_backend.Interfaces.Repositories;

namespace Solo_Mate_backend.Services.Administration.Policies;

public sealed class ReportAuthorizationPolicy
{
    public const string AdministratorRole =
        "SYSTEM_ADMINISTRATOR";

    private readonly IAdminReportRepository _repository;

    public ReportAuthorizationPolicy(
        IAdminReportRepository repository)
    {
        _repository = repository;
    }

    public async Task<Guid?> ResolveAdministratorIdAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (principal.Identity is not ClaimsIdentity identity ||
            !identity.IsAuthenticated)
        {
            return null;
        }

        if (!identity.HasClaim(
            identity.RoleClaimType,
            AdministratorRole))
        {
            return null;
        }

        var subjectClaims = identity
            .FindAll("sub")
            .ToArray();

        if (subjectClaims.Length != 1)
        {
            return null;
        }

        if (!Guid.TryParse(
                subjectClaims[0].Value,
                out var administratorId) ||
            administratorId == Guid.Empty)
        {
            return null;
        }

        var isActiveAdministrator =
            await _repository.IsActiveAdministratorAsync(
                administratorId,
                cancellationToken);

        if (!isActiveAdministrator)
        {
            return null;
        }

        return administratorId;
    }
}
