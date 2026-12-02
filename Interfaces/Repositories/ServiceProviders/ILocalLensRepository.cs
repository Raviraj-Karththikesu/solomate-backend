using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

/// <summary>
/// Read-only traveler view of provider listings. Only listings whose status is
/// Published, whose business is Approved and whose category is active are exposed;
/// provider identity beyond the business name is never returned.
/// </summary>
public interface ILocalLensRepository
{
    Task<LocalLensPageDto> SearchPublishedAsync(
        string? categorySlug,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<LocalLensListingDto?> GetPublishedAsync(
        Guid listingId,
        CancellationToken cancellationToken = default);
}
