using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IAdminListingService
{
    Task<PagedResult<AdminListingDto>> ListAsync(ClaimsPrincipal principal, AdminListingQuery query, CancellationToken ct);
    Task<AdminListingDto> ReviewAsync(ClaimsPrincipal principal, Guid id, AdminListingReviewRequest request, CancellationToken ct);
    /// <summary>A listing image for review (any status); null when it does not exist.</summary>
    Task<(string StorageKey, string MediaType)?> GetMediaAsync(ClaimsPrincipal principal, Guid id, Guid mediaId, CancellationToken ct);
    Task<AdminListingDto> SetStatusAsync(ClaimsPrincipal principal, Guid id, AdminListingStatusRequest request, CancellationToken ct);
    Task<AdminListingDto> UpdateAsync(ClaimsPrincipal principal, Guid id, AdminListingUpdateRequest request, CancellationToken ct);
}
