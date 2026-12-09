using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.PackChecker.Persistence;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories;

public sealed class PackCheckerRepository(PackCheckerDbContext db) : IPackCheckerRepository
{
    public async Task<TravelerPackList?> ReadAsync(Guid travelerId, CancellationToken ct)
    {
        try
        {
            return await db.TravelerPackLists.AsNoTracking().SingleOrDefaultAsync(x => x.TravelerId == travelerId, ct);
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            throw new PackSchemaUnavailableException(ex);
        }
    }

    public async Task<bool> TrySaveAsync(Guid travelerId, long expectedRevision, string tripJson, CancellationToken ct)
    {
        if (expectedRevision > 0)
        {
            var changed = await db.TravelerPackLists
                .Where(x => x.TravelerId == travelerId && x.Revision == expectedRevision)
                .ExecuteUpdateAsync(update => update.SetProperty(x => x.TripJson, tripJson)
                    .SetProperty(x => x.Revision, x => x.Revision + 1), ct);
            return changed == 1;
        }

        var entry = db.TravelerPackLists.Add(new TravelerPackList
            { TravelerId = travelerId, Revision = 1, TripJson = tripJson });
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return false;
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }
}
