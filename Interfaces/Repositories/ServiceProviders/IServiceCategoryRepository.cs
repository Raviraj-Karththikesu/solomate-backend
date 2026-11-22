using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

/// <summary>
/// Read-only service category catalogue contract.
/// </summary>
public interface IServiceCategoryRepository
{
    Task<IReadOnlyList<ServiceCategoryDto>> GetActiveCategoriesAsync(
        CancellationToken cancellationToken = default);

    Task<bool> IsActiveCategoryAsync(
        Guid categoryId,
        CancellationToken cancellationToken = default);
}
