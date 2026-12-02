using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IAdminListingService
{
    Task<PagedResult<AdminListingDto>> ListAsync(ClaimsPrincipal principal, AdminListingQuery query, CancellationToken ct);
    Task<AdminListingDto> ReviewAsync(ClaimsPrincipal principal, Guid id, AdminListingReviewRequest request, CancellationToken ct);
}
