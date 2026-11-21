using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;

namespace Solo_Mate_backend.Repositories.Authentication;

public sealed class ExternalIdentityRepository
    : IExternalIdentityRepository
{
    private readonly AppDbContext _context;

    public ExternalIdentityRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ExternalIdentity?>
        GetByProviderAndSubjectAsync(
            string provider,
            string providerSubject,
            CancellationToken cancellationToken = default)
    {
        return await _context.ExternalIdentities
            .AsTracking()
            .SingleOrDefaultAsync(
                identity =>
                    identity.Provider == provider &&
                    identity.ProviderSubject == providerSubject,
                cancellationToken);
    }

    public async Task<IReadOnlyList<ExternalIdentity>>
        GetByUserIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
    {
        return await _context.ExternalIdentities
            .AsTracking()
            .Where(identity => identity.UserId == userId)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        ExternalIdentity identity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);

        await _context.ExternalIdentities.AddAsync(
            identity,
            cancellationToken);
    }
}
