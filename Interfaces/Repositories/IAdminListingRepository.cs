using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminListingRepository
{
    Task<PagedResult<AdminListingDto>> ListAsync(Guid actor, AdminListingQuery query, CancellationToken ct);
    Task<AdminListingDto?> ReviewAsync(Guid actor, Guid id, AdminListingReviewRequest request, CancellationToken ct);
    Task<(string StorageKey, string MediaType)?> GetMediaAsync(Guid actor, Guid id, Guid mediaId, CancellationToken ct);
}
