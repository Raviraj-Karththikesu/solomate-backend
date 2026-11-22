using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Provides the active category catalogue.
/// The existing controller enforces caller authorization.
/// This service does not modify category records.
/// </summary>
public sealed class ServiceCategoryService
    : IServiceCategoryService
{
    private readonly IServiceCategoryRepository _repository;

    public ServiceCategoryService(
        IServiceCategoryRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);

        _repository = repository;
    }

    public Task<IReadOnlyList<ServiceCategoryDto>>
        GetActiveCategoriesAsync(
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return _repository.GetActiveCategoriesAsync(
            cancellationToken);
    }
}
