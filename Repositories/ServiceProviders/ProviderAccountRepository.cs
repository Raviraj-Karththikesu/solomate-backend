using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Repositories.ServiceProviders;

public sealed class ProviderAccountRepository
    : IProviderAccountRepository
{
    private readonly AppDbContext _context;

    public ProviderAccountRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<User?> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return null;
        }

        return await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                user => user.UserId == userId,
                cancellationToken);
    }
}
