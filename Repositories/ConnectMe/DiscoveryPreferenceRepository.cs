using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories.ConnectMe;

public sealed class DiscoveryPreferenceRepository(AppDbContext db) : IDiscoveryPreferenceRepository
{
    public async Task<DiscoveryPreferencesDto> GetAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        var row = await db.DiscoveryPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        return Map(row);
    }

    public async Task<DiscoveryPreferencesDto> UpsertAsync(
        Guid userId,
        DiscoveryPreferencesDto preferences,
        CancellationToken cancellationToken = default)
    {
        var row = await db.DiscoveryPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        if (row is null)
        {
            row = new DiscoveryPreference { UserId = userId };
            db.DiscoveryPreferences.Add(row);
        }

        row.DiscoveryEnabled = preferences.DiscoveryEnabled;
        row.ShowOnlineStatus = preferences.ShowOnlineStatus;
        row.NearMeEnabled = preferences.NearMeEnabled;
        row.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return Map(row);
    }

    private static DiscoveryPreferencesDto Map(DiscoveryPreference? row) => new()
    {
        DiscoveryEnabled = row?.DiscoveryEnabled ?? false,
        ShowOnlineStatus = row?.ShowOnlineStatus ?? false,
        NearMeEnabled = row?.NearMeEnabled ?? false
    };
}
