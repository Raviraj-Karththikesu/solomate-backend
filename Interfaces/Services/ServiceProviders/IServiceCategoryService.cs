using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Services.ServiceProviders;

public interface IServiceCategoryService
{
    Task<IReadOnlyList<ServiceCategoryDto>> GetActiveCategoriesAsync(
        CancellationToken cancellationToken = default);
}
