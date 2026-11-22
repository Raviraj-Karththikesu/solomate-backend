
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Interfaces.Repositories;

namespace Solo_Mate_backend.Repositories;

public sealed class AdminDashboardRepository
    : IAdminDashboardRepository
{
    private readonly AppDbContext _context;

    public AdminDashboardRepository(
        AppDbContext context)
    {
        _context = context;
    }

    public async Task<int> CountUsersAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .CountAsync(cancellationToken);
    }
}
