using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Services.Administration;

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
        var ct = cancellationToken;
        var now = DateTimeOffset.UtcNow;
        var active = AdminHelpService.ActiveStatuses;
        var waitingSince = now.AddMinutes(-5);
        var weekAgo = now.AddDays(-7);
        var places = _context.Attractions.AsNoTracking()
            .Where(a => a.IsActive && a.GooglePlaceId == null);

        // One query at a time: a DbContext does not allow parallel queries.
        return new DashboardSummaryDto
        {
            TotalUsers = await _context.Users.CountAsync(ct),
            PendingProviders = await _context.ProviderProfiles.CountAsync(p => p.Status == "PendingReview", ct),
            PendingListings = await _context.ProviderListings.CountAsync(l => l.Status == "PendingReview", ct),
            OpenReports = await _context.Reports.CountAsync(r => r.Status == "Open" || r.Status == "Reviewing", ct),
            SuspendedUsers = await _context.Users.CountAsync(u => !u.IsActive, ct),
            Travelers = await _context.Users.CountAsync(u => u.Role == UserRole.Traveler && !u.Email.EndsWith("@solomate.local"), ct),
            ServiceProviders = await _context.Users.CountAsync(u => u.Role == UserRole.ServiceProvider, ct),

            ActiveHelpRequests = await _context.HelpRequests.CountAsync(r => active.Contains(r.Status), ct),
            HelpRequestsWaitingTooLong = await _context.HelpRequests.CountAsync(r =>
                active.Contains(r.Status) &&
                r.CreatedAt < waitingSince &&
                !_context.HelpAssignments.Any(a => a.HelpRequestId == r.Id), ct),


            ActivePlaces = await places.CountAsync(ct),
            ActivePlacesWithoutPhotos = await places.CountAsync(a =>
                !_context.AttractionMedia.Any(m => m.AttractionId == a.AttractionId), ct),
            ActivePlacesWithoutInterests = await places.CountAsync(a =>
                !_context.AttractionInterests.Any(i => i.AttractionId == a.AttractionId), ct),

            TripsCreatedLast7Days = await _context.Trips.CountAsync(t => t.CreatedAtUtc >= weekAgo, ct)
        };
    }
}
