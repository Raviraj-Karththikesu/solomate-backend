using System.Security.Claims;
using Solo_Mate_backend.Interfaces.Repositories;

namespace Solo_Mate_backend.Services.Administration.Policies;

public static class AdminAuditAuthorizationPolicy
{
    private const string AdministratorRole =
        "SYSTEM_ADMINISTRATOR";

    public static async Task<Guid?>
        ResolveAuthorizedAdministratorAsync(
            ClaimsPrincipal principal,
            IAdminAuditRepository repository,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(repository);

        cancellationToken.ThrowIfCancellationRequested();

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

        var subjectClaims = identity.Claims
            .Where(claim => claim.Type == "sub")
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
            await repository.IsActiveAdministratorAsync(
                administratorId,
                cancellationToken);

        if (!isActiveAdministrator)
        {
            return null;
        }

        return administratorId;
    }
}