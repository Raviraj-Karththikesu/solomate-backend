using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.TripPlanning;

// Reuses existing TripStops.StopStatus and Trips.RowVersion. No GPS or schema changes.
public static class TripProgressWriter
{
    public sealed record Result(int StatusCode, byte[]? RowVersion = null);

    public static bool IsAction(string? status) => status is "Current" or "Visited" or "Skipped";
    public static bool IsOpen(string? status) => status is "Pending" or "Current";
    public static bool CanTransition(string? from, string? to) => IsAction(to) &&
        (IsOpen(from) || (from == to && (from is "Visited" or "Skipped")));

    public static async Task<Result> WriteAsync(AppDbContext db, Guid userId, Guid tripId,
        Guid stopId, string status, byte[] version, CancellationToken ct)
    {
        if (userId == Guid.Empty || tripId == Guid.Empty || stopId == Guid.Empty ||
            !IsAction(status) || version is not { Length: 8 }) return new(400);
        if (db.ChangeTracker.HasChanges()) throw new InvalidOperationException("Pending database changes.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (!await db.Users.AsNoTracking().AnyAsync(u => u.UserId == userId && u.IsActive &&
                    u.Role == UserRole.Traveler && !db.Set<AccountRestriction>().Any(r =>
                        r.UserId == u.UserId && r.EndedAt == null), ct)) return new(404);
            var trip = await db.Trips.AsTracking().SingleOrDefaultAsync(t =>
                t.TripId == tripId && t.UserId == userId && !t.IsDeleted, ct);
            if (trip is null) return new(404);
            var stops = await db.TripStops.AsTracking().Where(s => s.TripId == tripId &&
                db.ItineraryDays.Any(d => d.TripId == tripId && d.DayId == s.DayId && d.IsActive)).ToListAsync(ct);
            var stop = stops.SingleOrDefault(s => s.TripStopId == stopId);
            if (stop is null) return new(404);
            if (trip.Status != "InProgress" || !trip.RowVersion.SequenceEqual(version)) return new(409);
            if (!CanTransition(stop.StopStatus, status)) return new(409);
            if (status == "Current")
                foreach (var other in stops.Where(s => s.TripStopId != stopId && s.StopStatus == "Current"))
                    other.StopStatus = "Pending";
            stop.StopStatus = status;
            // Always advance the parent's concurrency token, including repeated actions.
            db.Entry(trip).Property(t => t.RowVersion).OriginalValue = version.ToArray();
            trip.UpdatedAtUtc = DateTimeOffset.UtcNow;
            db.Entry(trip).Property(t => t.UpdatedAtUtc).IsModified = true;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(200, trip.RowVersion.ToArray());
        }
        catch (DbUpdateConcurrencyException) { return new(409); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 1205 }) { return new(409); }
        catch (SqlException ex) when (ex.Number == 1205) { return new(409); }
        finally { db.ChangeTracker.Clear(); }
    }
}
