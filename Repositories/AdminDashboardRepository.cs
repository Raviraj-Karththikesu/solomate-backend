using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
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

    public async Task<DashboardSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        return new DashboardSummaryDto
        {
            TotalUsers = await _context.Users
                .CountAsync(cancellationToken),
            PendingProviders = await _context.ProviderProfiles
                .CountAsync(p => p.Status == "PendingReview", cancellationToken),
            PendingListings = await _context.ProviderListings
                .CountAsync(l => l.Status == "PendingReview", cancellationToken),
            OpenReports = await _context.Reports
                .CountAsync(r => r.Status == "Open" || r.Status == "Reviewing", cancellationToken),
            SuspendedUsers = await _context.Users
                .CountAsync(u => !u.IsActive, cancellationToken)
        };
    }
}
