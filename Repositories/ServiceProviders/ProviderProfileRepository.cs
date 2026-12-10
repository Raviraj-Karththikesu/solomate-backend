using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Repositories.ServiceProviders;

/// <summary>
/// Provides owner-scoped profile reads and authorized
/// provider-visible review feedback.
/// </summary>
public sealed class ProviderProfileRepository
    : IProviderProfileRepository
{
    private readonly AppDbContext _context;

    public ProviderProfileRepository(AppDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public async Task<ProviderProfileDto?> GetByOwnerUserIdAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        if (ownerUserId == Guid.Empty)
        {
            return null;
        }

        var query =
            from profile in _context.ProviderProfiles.AsNoTracking()
            join user in _context.Users.AsNoTracking()
                on profile.OwnerUserId equals user.UserId

            where profile.OwnerUserId == ownerUserId
                && user.IsActive
                && user.Role == UserRole.ServiceProvider

            select new
            {
                profile.ProviderId,
                profile.BusinessName,
                profile.Description,
                profile.CategoryId,
                CategoryName = _context.ServiceCategories
                    .AsNoTracking()
                    .Where(category =>
                        category.CategoryId == profile.CategoryId)
                    .Select(category => category.Name)
                    .FirstOrDefault(),
                profile.LocationLabel,
                profile.ContactEmail,
                profile.ContactPhone,
                profile.Status,
                profile.RowVersion,

                ReviewFeedback = _context.ProviderReviewDecisions
                    .AsNoTracking()
                    .Where(review =>
                        review.ProviderId == profile.ProviderId)
                    .OrderByDescending(review => review.CreatedAt)
                    .ThenByDescending(review => review.DecisionId)
                    .Select(review => review.Reason)
                    .FirstOrDefault()
            };

        var result = await query.SingleOrDefaultAsync(
            cancellationToken);

        if (result is null)
        {
            return null;
        }

        if (result.RowVersion is not { Length: 8 })
        {
            throw new InvalidOperationException(
                "Invalid persisted provider profile rowversion.");
        }

        return new ProviderProfileDto
        {
            ProviderId = result.ProviderId,
            BusinessName = result.BusinessName,
            Description = result.Description,
            CategoryId = result.CategoryId,
            CategoryName = result.CategoryName,
            LocationLabel = result.LocationLabel,
            ContactEmail = result.ContactEmail,
            ContactPhone = result.ContactPhone,
            Status = result.Status,
            Version = Convert.ToBase64String(result.RowVersion),
            ReviewFeedback = result.ReviewFeedback,
            AllowedEditFields = Solo_Mate_backend.Services.ServiceProviders.ProviderProfileMutationPolicy.GetAllowedEditFields(result.Status)

            // AllowedEditFields remains empty until the
            // application service evaluates approved edit policies.
        };
    }
}
