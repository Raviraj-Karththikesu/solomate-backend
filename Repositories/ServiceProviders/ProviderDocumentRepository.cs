using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Repositories.ServiceProviders;

/// <summary>
/// Provides authorized document metadata for the
/// authenticated provider's own business profile.
/// </summary>
public sealed class ProviderDocumentRepository
    : IProviderDocumentRepository
{
    private readonly AppDbContext _context;

    public ProviderDocumentRepository(AppDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public async Task<IReadOnlyList<ProviderDocumentDto>?>
        GetOwnedDocumentsAsync(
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

                Items = _context.ProviderDocuments
                    .AsNoTracking()
                    .Where(document =>
                        document.ProviderId == profile.ProviderId)
                    .OrderBy(document => document.DocumentType)
                    .ThenBy(document => document.DocumentId)
                    .Select(document => new
                    {
                        document.DocumentId,
                        document.ProviderId,
                        document.DocumentType,
                        document.ExpiresAt
                    })
                    .ToList()
            };

        var result = await query
            .AsSingleQuery()
            .SingleOrDefaultAsync(cancellationToken);

        if (result is null)
        {
            return null;
        }

        return result.Items
            .Select(document => new ProviderDocumentDto
            {
                DocumentId = document.DocumentId,
                ProviderId = document.ProviderId,
                DocumentType = document.DocumentType,

                // Preserve the original instant and UTC semantics.
                ExpiresAt = document.ExpiresAt?.UtcDateTime
            })
            .ToArray();
    }
}
