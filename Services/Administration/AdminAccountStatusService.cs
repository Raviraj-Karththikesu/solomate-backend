using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Administration.Policies;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Services.Administration;

public sealed class AdminAccountStatusService(IAdminAccountStatusRepository writer, IAdminAuditRepository eligibility)
    : IAdminAccountStatusService
{
    public async Task<UserAdminDto> ChangeAsync(ClaimsPrincipal principal, Guid targetId, UserStatusRequest request,
        CancellationToken cancellationToken)
    {
        var actor = await AdminAuditAuthorizationPolicy.ResolveAuthorizedAdministratorAsync(principal, eligibility,
            cancellationToken) ?? throw new AdminRequestException(AdminFailure.Forbidden);
        var identity = (ClaimsIdentity)principal.Identity!;
        var families = identity.FindAll(AuthConstants.JwtClaims.SessionFamilyId).ToArray();
        if (families.Length != 1 || !Guid.TryParse(families[0].Value, out var family) || family == Guid.Empty)
            throw new AdminRequestException(AdminFailure.Forbidden);
        if (targetId == Guid.Empty || request == null ||
            !Validator.TryValidateObject(request, new ValidationContext(request), null, true))
            throw new AdminRequestException(AdminFailure.InvalidInput);
        if (actor == targetId)
            throw new AdminRequestException(AdminFailure.Forbidden);

        return await writer.ChangeAsync(actor, family, targetId, request, cancellationToken)
            ?? throw new NotFoundException("User not found.");
    }
}
