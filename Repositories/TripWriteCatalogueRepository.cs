using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Interfaces.Repositories;

namespace Solo_Mate_backend.Repositories;

public sealed class TripWriteCatalogueRepository
    : ITripWriteCatalogueRepository
{
    private readonly AppDbContext _context;

    public TripWriteCatalogueRepository(
        AppDbContext context)
    {
        _context = context;
    }

    public async Task<TripCatalogueValidationResult>
        ValidateAsync(
            Guid districtId,
            IReadOnlyCollection<Guid> attractionIds,
            IReadOnlyCollection<Guid> interestIds,
            CancellationToken cancellationToken = default)
    {
        bool districtExists =
            await _context.Districts
                .AsNoTracking()
                .AnyAsync(d =>
                    d.DistrictId == districtId &&
                    d.IsActive,
                    cancellationToken);

        var requestedAttractions = attractionIds
            .Distinct()
            .ToArray();

        var requestedInterests = interestIds
            .Distinct()
            .ToArray();

        Guid[] validAttractions = Array.Empty<Guid>();

        if (requestedAttractions.Length > 0)
        {
            validAttractions =
                await _context.Attractions.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(a =>
                        requestedAttractions.Contains(
                            a.AttractionId) &&
                        a.IsActive &&
                        _context.Districts.Any(d =>
                            d.DistrictId == a.DistrictId &&
                            d.IsActive))
                    .Select(a => a.AttractionId)
                    .ToArrayAsync(cancellationToken);
        }

        Guid[] validInterests = Array.Empty<Guid>();

        if (requestedInterests.Length > 0)
        {
            validInterests =
                await _context.Interests
                    .AsNoTracking()
                    .Where(i =>
                        requestedInterests.Contains(
                            i.InterestId) &&
                        i.IsActive)
                    .Select(i => i.InterestId)
                    .ToArrayAsync(cancellationToken);
        }

        var invalidAttractions =
            requestedAttractions
                .Except(validAttractions)
                .ToArray();

        var invalidInterests =
            requestedInterests
                .Except(validInterests)
                .ToArray();

        return new TripCatalogueValidationResult(
            districtExists,
            invalidAttractions,
            invalidInterests);
    }
}
