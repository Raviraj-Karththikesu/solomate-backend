using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

namespace Solo_Mate_backend.Repositories;

public sealed class AttractionRepository
    : IAttractionRepository
{
    private readonly AppDbContext _context;

    private readonly IPlaceDetailsProvider? _places;

    public AttractionRepository(AppDbContext context, IPlaceDetailsProvider? places = null)
    {
        _context = context;
        _places = places;
    }

    public async Task<IReadOnlyList<AttractionDto>>
        GetCandidatesAsync(
            Guid districtId,
            IReadOnlyCollection<Guid> interestIds,
            string? search,
            CancellationToken cancellationToken = default)
    {
        var query = _context.Attractions
            .AsNoTracking()
            .Where(a =>
                a.IsActive &&
                a.DistrictId == districtId &&
                _context.Districts.Any(d =>
                    d.DistrictId == a.DistrictId &&
                    d.IsActive));

        if (!string.IsNullOrWhiteSpace(search))
        {
            string searchTerm = search.Trim();

            query = query.Where(a =>
                a.Name.Contains(searchTerm) ||
                (a.Description != null &&
                 a.Description.Contains(searchTerm)));
        }

        var selectedIds = interestIds
            .Distinct()
            .ToArray();

        if (selectedIds.Length > 0)
        {
            query = query.Where(a =>
                _context.AttractionInterests.Any(ai =>
                    ai.AttractionId == a.AttractionId &&
                    selectedIds.Contains(ai.InterestId) &&
                    _context.Interests.Any(i =>
                        i.InterestId == ai.InterestId &&
                        i.IsActive)));
        }

        var attractions = await query
            .OrderBy(a => a.Name)
            .ThenBy(a => a.AttractionId)
            .ToListAsync(cancellationToken);

        return await MapAttractionsAsync(
            attractions,
            cancellationToken);
    }

    public async Task<AttractionDto?> GetByIdAsync(
        Guid attractionId,
        CancellationToken cancellationToken = default)
    {
        var attraction = await _context.Attractions.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(a =>
                a.AttractionId == attractionId &&
                a.IsActive &&
                _context.Districts.Any(d =>
                    d.DistrictId == a.DistrictId &&
                    d.IsActive),
                cancellationToken);

        if (attraction is null)
        {
            return null;
        }

        if (attraction.GooglePlaceId is string placeId)
            return await GoogleTripPlaceResolver.ResolveAsync(_places, attraction.DistrictId, attraction.AttractionId, placeId, cancellationToken);

        var results = await MapAttractionsAsync(
            new[] { attraction },
            cancellationToken);

        return results.FirstOrDefault();
    }

    private async Task<IReadOnlyList<AttractionDto>>
        MapAttractionsAsync(
            IReadOnlyList<Attraction> attractions,
            CancellationToken cancellationToken)
    {
        if (attractions.Count == 0)
        {
            return Array.Empty<AttractionDto>();
        }

        var attractionIds = attractions
            .Select(a => a.AttractionId)
            .ToArray();

        var interestLinks =
            await (
                from link in _context.AttractionInterests
                    .AsNoTracking()

                join interest in _context.Interests
                    .AsNoTracking()

                on link.InterestId equals interest.InterestId

                where attractionIds.Contains(
                    link.AttractionId)

                && interest.IsActive

                select new
                {
                    link.AttractionId,
                    link.InterestId
                }
            ).ToListAsync(cancellationToken);

        var lookup = interestLinks.ToLookup(
            x => x.AttractionId,
            x => x.InterestId);

        // First photo (lowest sort order) of each place, if an administrator uploaded one.
        var photos = (await _context.AttractionMedia
                .AsNoTracking()
                .Where(m => attractionIds.Contains(m.AttractionId))
                .Select(m => new { m.AttractionId, m.MediaId, m.SortOrder })
                .ToListAsync(cancellationToken))
            .GroupBy(m => m.AttractionId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(m => m.SortOrder).First().MediaId);

        return attractions.Select(a =>
            new AttractionDto
            {
                AttractionId = a.AttractionId,

                DistrictId = a.DistrictId,

                Name = a.Name,

                Description = a.Description,

                ImageUrl = photos.TryGetValue(a.AttractionId, out var mediaId)
                    ? $"/api/v1/attractions/{a.AttractionId:D}/photos/{mediaId:D}"
                    : null,

                Latitude = (double)a.Latitude,

                Longitude = (double?)a.Longitude,

                DefaultVisitMinutes =
                    a.DefaultVisitMinutes,

                HoursSource = a.HoursSource,

                InterestIds = lookup[a.AttractionId]
                    .Distinct()
                    .OrderBy(id => id)
                    .ToArray()
            }).ToArray();
    }

    public async Task<IReadOnlyList<CatalogueItemDto>> GetActiveDistrictsAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Districts
            .AsNoTracking()
            .Where(d => d.IsActive)
            .OrderBy(d => d.Name)
            .ThenBy(d => d.DistrictId)
            .Select(d => new CatalogueItemDto { Id = d.DistrictId, Name = d.Name })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CatalogueItemDto>> GetActiveInterestsAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Interests
            .AsNoTracking()
            .Where(i => i.IsActive)
            .OrderBy(i => i.Name)
            .ThenBy(i => i.InterestId)
            .Select(i => new CatalogueItemDto { Id = i.InterestId, Name = i.Name })
            .ToListAsync(cancellationToken);
    }
}
