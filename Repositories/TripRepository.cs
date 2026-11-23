using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories;

namespace Solo_Mate_backend.Repositories;

public sealed class TripRepository : ITripRepository
{
    private readonly AppDbContext _context;

    public TripRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<UpcomingTripSummaryDto>> GetUpcomingTripsAsync(
        Guid userId,
        DateOnly sriLankaToday,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("A valid traveler identifier is required.", nameof(userId));

        return await (
            from trip in _context.Trips.AsNoTracking()
            join district in _context.Districts.AsNoTracking()
                on trip.DistrictId equals district.DistrictId
            where trip.UserId == userId
                && !trip.IsDeleted
                && trip.Status == "Saved"
                && trip.StartDate >= sriLankaToday
                && _context.Users.Any(user => user.UserId == userId
                    && user.IsActive
                    && user.Role == UserRole.Traveler
                    && !_context.Set<AccountRestriction>()
                        .Any(restriction =>
                            restriction.UserId == user.UserId
                            && restriction.EndedAt == null))
            orderby trip.StartDate, trip.TripId
            select new UpcomingTripSummaryDto
            {
                TripId = trip.TripId,
                Title = trip.Title,
                DistrictId = trip.DistrictId,
                DistrictName = district.Name,
                StartDate = trip.StartDate,
                EndDate = trip.EndDate,
                Status = trip.Status
            })
            .Take(3)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResultDto<TripListItemDto>>
        GetByUserIdAsync(
            Guid userId,
            TripListQuery query,
            CancellationToken cancellationToken = default)
    {
        var trips = _context.Trips
            .AsNoTracking()
            .Where(t =>
                t.UserId == userId &&
                !t.IsDeleted &&
                _context.Users.Any(user =>
                    user.UserId == userId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&
                    !_context.Set<AccountRestriction>()
                        .Any(restriction =>
                            restriction.UserId == user.UserId &&
                            restriction.EndedAt == null)));

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            trips = trips.Where(t =>
                t.Status == query.Status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string search = query.Search.Trim();

            trips = trips.Where(t =>
                t.Title.Contains(search) ||
                _context.Districts.Any(d =>
                    d.DistrictId == t.DistrictId &&
                    d.Name.Contains(search)));
        }

        int totalCount = await trips.CountAsync(
            cancellationToken);

        long offset =
            ((long)query.Page - 1) * query.PageSize;

        if (offset >= totalCount)
        {
            return new PagedResultDto<TripListItemDto>
            {
                Items = Array.Empty<TripListItemDto>(),
                Page = query.Page,
                PageSize = query.PageSize,
                TotalCount = totalCount
            };
        }

        var rows = await (
            from trip in trips

            join district in _context.Districts
                .AsNoTracking()

            on trip.DistrictId equals district.DistrictId

            orderby trip.StartDate descending,
                trip.CreatedAtUtc descending,
                trip.TripId

            select new
            {
                Trip = trip,

                DistrictName = district.Name,

                TotalStops = _context.TripStops.Count(s =>
                    s.TripId == trip.TripId &&
                    _context.ItineraryDays.Any(d =>
                        d.TripId == s.TripId &&
                        d.DayId == s.DayId &&
                        d.IsActive))
            }
        )
        .Skip((int)offset)
        .Take(query.PageSize)
        .ToListAsync(cancellationToken);

        var items = rows.Select(row =>
            new TripListItemDto
            {
                TripId = row.Trip.TripId,

                Title = row.Trip.Title,

                DistrictId = row.Trip.DistrictId,

                DistrictName = row.DistrictName,

                StartDate = row.Trip.StartDate,

                EndDate = row.Trip.EndDate,

                Status = row.Trip.Status,

                TotalDays =
                    row.Trip.EndDate.DayNumber -
                    row.Trip.StartDate.DayNumber + 1,

                TotalStops = row.TotalStops,

                TotalDistanceMeters = null,

                TotalTravelDurationSeconds = null,

                CreatedAtUtc = row.Trip.CreatedAtUtc,

                UpdatedAtUtc =
                    row.Trip.UpdatedAtUtc ??
                    row.Trip.CreatedAtUtc
            }).ToArray();

        return new PagedResultDto<TripListItemDto>
        {
            Items = items,

            Page = query.Page,

            PageSize = query.PageSize,

            TotalCount = totalCount
        };
    }

    public async Task<TripDetailsDto?> GetByIdAsync(
        Guid tripId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        // Keep the trip and its child records consistent
        // throughout the detail read.

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var tripRow = await (
            from t in _context.Trips.AsNoTracking()

            join district in _context.Districts
                .AsNoTracking()

            on t.DistrictId equals district.DistrictId

            where t.TripId == tripId &&
                  t.UserId == userId &&
                  !t.IsDeleted &&
                  _context.Users.Any(user =>
                      user.UserId == userId &&
                      user.IsActive &&
                      user.Role == UserRole.Traveler &&
                      !_context.Set<AccountRestriction>()
                          .Any(restriction =>
                              restriction.UserId == user.UserId &&
                              restriction.EndedAt == null))

            select new
            {
                Trip = t,
                DistrictName = district.Name
            }
        ).SingleOrDefaultAsync(cancellationToken);

        if (tripRow is null)
        {
            return null;
        }

        var trip = tripRow.Trip;

        // Retrieve active itinerary days.

        var days = await _context.ItineraryDays
            .AsNoTracking()
            .Where(d =>
                d.TripId == tripId &&
                d.IsActive)
            .OrderBy(d => d.DayNumber)
            .ToListAsync(cancellationToken);

        // Retrieve stops and attraction display names.

        var stops = await (
            from stop in _context.TripStops.AsNoTracking()

            join attraction in _context.Attractions
                .AsNoTracking()

            on stop.AttractionId equals
                attraction.AttractionId

            join day in _context.ItineraryDays
                .AsNoTracking()

            on new
            {
                stop.TripId,
                stop.DayId
            }
            equals new
            {
                day.TripId,
                day.DayId
            }

            where stop.TripId == tripId &&
                  day.IsActive

            orderby day.DayNumber, stop.SortOrder

            select new TripStopDto
            {
                TripStopId = stop.TripStopId,

                TripId = stop.TripId,

                DayId = stop.DayId,

                AttractionId = stop.AttractionId,

                AttractionName = attraction.Name,

                SortOrder = stop.SortOrder,

                VisitMinutes = stop.VisitMinutes,

                PlannedArrivalUtc =
                    stop.PlannedArrivalUtc,

                PlannedDepartureUtc =
                    stop.PlannedDepartureUtc,

                Notes = stop.Notes,

                StopStatus = stop.StopStatus
            }
        ).ToListAsync(cancellationToken);

        var stopsByDay = stops.ToLookup(
            s => s.DayId);

        var itineraryDays = days.Select(day =>
            new ItineraryDayDto
            {
                DayId = day.DayId,

                TripId = day.TripId,

                DayNumber = day.DayNumber,

                LocalDate = day.LocalDate,

                PlannedStartLocal =
                    day.PlannedStartLocal,

                Notes = day.Notes,

                IsActive = day.IsActive,

                Stops = stopsByDay[day.DayId]
                    .OrderBy(s => s.SortOrder)
                    .ToArray()
            }).ToArray();

        // Retrieve selected interests.

        var interestIds =
            await _context.ActivitySelections
                .AsNoTracking()
                .Where(s => s.TripId == tripId)
                .Select(s => s.InterestId)
                .OrderBy(id => id)
                .ToListAsync(cancellationToken);

        // Resolve saved origin and destination.

        var startPoint = await GetLocationDetailsAsync(
            trip.StartLocationId,
            trip.StartLatitude,
            trip.StartLongitude,
            trip.StartLocationSource,
            cancellationToken);

        var destination = await GetLocationDetailsAsync(
            trip.DestinationLocationId,
            trip.DestinationLatitude,
            trip.DestinationLongitude,
            trip.DestinationLocationSource,
            cancellationToken);

        int totalDays =
            trip.EndDate.DayNumber -
            trip.StartDate.DayNumber + 1;

        var result = new TripDetailsDto
        {
            TripId = trip.TripId,

            UserId = trip.UserId,

            Title = trip.Title,

            DistrictId = trip.DistrictId,

            DistrictName = tripRow.DistrictName,

            StartPoint = startPoint,

            Destination = destination,

            StartDate = trip.StartDate,

            EndDate = trip.EndDate,

            Status = trip.Status,

            TravelMode = trip.TravelMode,

            InterestIds = interestIds,

            Days = itineraryDays,

            Summary = new TripSummaryDto
            {
                TotalDays = totalDays,

                TotalStops = stops.Count,

                TotalVisitMinutes = stops.Sum(
                    s => (long)s.VisitMinutes),

                TotalDistanceMeters = null,

                TotalTravelDurationSeconds = null,

                LastCalculatedAtUtc = null
            },

            CreatedAtUtc = trip.CreatedAtUtc,

            UpdatedAtUtc =
                trip.UpdatedAtUtc ??
                trip.CreatedAtUtc,

            // No approved opening-hours dataset is available in this release.
            // Recompute this limitation on reads; do not invent or persist hours.
            Warnings = stops.Count == 0
                ? Array.Empty<string>()
                : new[] { "Attraction opening hours are unverified. Confirm actual availability before travel." },

            RowVersion = trip.RowVersion
        };

        await transaction.CommitAsync(
            cancellationToken);

        return result;
    }

    private async Task<LocationDetailsDto?>
        GetLocationDetailsAsync(
            Guid? locationId,
            decimal? latitude,
            decimal? longitude,
            string source,
            CancellationToken cancellationToken)
    {
        var location = locationId.HasValue

            ? await _context.Locations
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    l => l.LocationId == locationId.Value,
                    cancellationToken)

            : null;

        decimal? resolvedLatitude =
            latitude ?? location?.Latitude;

        decimal? resolvedLongitude =
            longitude ?? location?.Longitude;

        if (location is null &&
            !resolvedLatitude.HasValue &&
            !resolvedLongitude.HasValue)
        {
            return null;
        }

        return new LocationDetailsDto
        {
            LocationId = locationId,

            Name = location?.Name,

            Source = source,

            Latitude = resolvedLatitude.HasValue
                ? (double?)resolvedLatitude.Value
                : null,

            Longitude = resolvedLongitude.HasValue
                ? (double?)resolvedLongitude.Value
                : null
        };
    }
}
