using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Repositories.ServiceProviders;

/// <summary>
/// Provides read-only access to active centralized
/// service categories.
/// </summary>
public sealed class ServiceCategoryRepository
    : IServiceCategoryRepository
{
    private readonly AppDbContext _context;

    public ServiceCategoryRepository(AppDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public async Task<IReadOnlyList<ServiceCategoryDto>>
        GetActiveCategoriesAsync(
            CancellationToken cancellationToken = default)
    {
        return await _context.ServiceCategories
            .AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .ThenBy(category => category.CategoryId)
            .Select(category => new ServiceCategoryDto
            {
                CategoryId = category.CategoryId,
                Name = category.Name,
                Slug = category.Slug,
                IsActive = category.IsActive
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsActiveCategoryAsync(
        Guid categoryId,
        CancellationToken cancellationToken = default)
    {
        if (categoryId == Guid.Empty)
        {
            return false;
        }

        return await _context.ServiceCategories
            .AsNoTracking()
            .AnyAsync(
                category =>
                    category.CategoryId == categoryId &&
                    category.IsActive,
                cancellationToken);
    }
}
