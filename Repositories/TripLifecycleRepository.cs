using System;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Services.TripPlanning;

namespace Solo_Mate_backend.Repositories;

public sealed class TripLifecycleRepository
    : ITripLifecycleRepository
{
    private readonly AppDbContext _context;

    private readonly TripLifecyclePolicy _policy;

    public TripLifecycleRepository(
        AppDbContext context,
        TripLifecyclePolicy policy)
    {
        _context = context;
        _policy = policy;
    }

    public async Task<TripWriteResult> ExecuteAsync(
        Guid userId,
        Guid tripId,
        TripLifecycleOperation operation,
        byte[] expectedVersion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty ||
            tripId == Guid.Empty)
        {
            throw new ValidationException(
                "Invalid user or trip identifier.");
        }

        if (!Enum.IsDefined(operation))
        {
            throw new ValidationException(
                "Invalid lifecycle operation.");
        }

        if (expectedVersion is null ||
            expectedVersion.Length != 8)
        {
            throw new ValidationException(
                "An eight-byte RowVersion is required.");
        }

        if (_context.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException(
                "The database context contains pending changes.");
        }

        byte[] version = expectedVersion.ToArray();

        // Begin the lifecycle transaction.

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        Trip? trip = null;

        try
        {
            // Confirm that the traveler is still active
            // and has no active account restriction.

            bool validTraveler =
                await _context.Users
                    .AsNoTracking()
                    .AnyAsync(user =>
                        user.UserId == userId &&
                        user.IsActive &&
                        user.Role == UserRole.Traveler &&
                        !_context.Set<AccountRestriction>()
                            .Any(restriction =>
                                restriction.UserId == user.UserId &&
                                restriction.EndedAt == null),
                        cancellationToken);

            if (!validTraveler)
            {
                return new TripWriteResult(
                    TripWriteOutcome.NotFound);
            }

            // Retrieve only an owned, non-deleted trip.

            trip = await _context.Trips
                .AsTracking()
                .SingleOrDefaultAsync(t =>
                    t.TripId == tripId &&
                    t.UserId == userId &&
                    !t.IsDeleted,
                    cancellationToken);

            if (trip is null)
            {
                return new TripWriteResult(
                    TripWriteOutcome.NotFound);
            }

            // Reject outdated versions.

            if (!trip.RowVersion.SequenceEqual(version))
            {
                return new TripWriteResult(
                    TripWriteOutcome.ConcurrencyConflict);
            }

            // Enforce server-side lifecycle rules.

            if (!_policy.CanExecute(
                trip.Status,
                operation))
            {
                return new TripWriteResult(
                    TripWriteOutcome.InvalidState);
            }

            // The released schema contains only the following known direct
            // Trip relationships. An added cross-module relationship needs
            // an approved dependency policy before cancellation/deletion.
            // This is a schema guard, not a substitute for checks on indirect
            // or external dependencies when those contracts become available.
            if (operation is TripLifecycleOperation.Cancel or TripLifecycleOperation.Delete)
            {
                bool hasUnreviewedDependency = _context.Model.GetEntityTypes()
                    .SelectMany(entity => entity.GetForeignKeys())
                    .Any(foreignKey =>
                        foreignKey.PrincipalEntityType.ClrType == typeof(Trip) &&
                        foreignKey.DeclaringEntityType.ClrType != typeof(ItineraryDay) &&
                        foreignKey.DeclaringEntityType.ClrType != typeof(TripStop) &&
                        foreignKey.DeclaringEntityType.ClrType != typeof(ActivitySelection));

                if (hasUnreviewedDependency)
                {
                    return new TripWriteResult(TripWriteOutcome.InvalidState);
                }
            }

            // Starting requires an active itinerary
            // containing at least one attraction.

            if (operation == TripLifecycleOperation.Start)
            {
                bool hasItinerary =
                    await _context.TripStops
                        .AsNoTracking()
                        .AnyAsync(stop =>
                            stop.TripId == tripId &&
                            _context.ItineraryDays.Any(day =>
                                day.TripId == tripId &&
                                day.DayId == stop.DayId &&
                                day.IsActive),
                            cancellationToken);

                if (!hasItinerary)
                {
                    return new TripWriteResult(
                        TripWriteOutcome.InvalidState);
                }
            }

            // Apply optimistic concurrency protection.

            _context.Entry(trip)
                .Property(t => t.RowVersion)
                .OriginalValue = version;

            var now = DateTimeOffset.UtcNow;

            switch (operation)
            {
                case TripLifecycleOperation.Start:

                    trip.Status = "InProgress";

                    break;

                case TripLifecycleOperation.Complete:

                    trip.Status = "Completed";

                    break;

                case TripLifecycleOperation.Cancel:

                    trip.Status = "Cancelled";

                    break;

                case TripLifecycleOperation.Delete:

                    trip.IsDeleted = true;

                    trip.DeletedAtUtc = now;

                    break;

                default:

                    throw new ValidationException(
                        "Unsupported lifecycle operation.");
            }

            trip.UpdatedAtUtc = now;

            _context.Entry(trip)
                .Property(t => t.UpdatedAtUtc)
                .IsModified = true;

            await _context.SaveChangesAsync(
                cancellationToken);

            var result = new TripWriteResult(
                TripWriteOutcome.Success,
                trip.TripId,
                trip.RowVersion.ToArray());

            await transaction.CommitAsync(
                cancellationToken);

            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return new TripWriteResult(
                TripWriteOutcome.ConcurrencyConflict);
        }
        finally
        {
            if (trip is not null)
            {
                _context.Entry(trip).State =
                    EntityState.Detached;
            }
        }
    }
}
