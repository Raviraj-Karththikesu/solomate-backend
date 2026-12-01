using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class AttractionService : IAttractionService
{
    private readonly IAttractionRepository
        _attractionRepository;

    public AttractionService(
        IAttractionRepository attractionRepository)
    {
        _attractionRepository = attractionRepository;
    }

    public async Task<PagedResultDto<AttractionDto>>
        SearchAsync(
            AttractionSearchRequest request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        Guid districtId = request.DistrictId!.Value;

        double startLat = request.StartLat!.Value;
        double startLng = request.StartLng!.Value;
        double radiusKm = request.RadiusKm!.Value;

        var interestIds = request.InterestIds?
            .Distinct()
            .ToArray() ?? Array.Empty<Guid>();

        var candidates =
            await _attractionRepository.GetCandidatesAsync(
                districtId,
                interestIds,
                request.Search?.Trim(),
                cancellationToken);

        var results = new List<AttractionDto>();

        foreach (var attraction in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (attraction.DistrictId != districtId)
            {
                continue;
            }

            if (!attraction.Latitude.HasValue ||
                !attraction.Longitude.HasValue)
            {
                continue;
            }

            if (!DistanceCalculator.IsValidCoordinates(
                attraction.Latitude.Value,
                attraction.Longitude.Value))
            {
                continue;
            }

            double distance =
                DistanceCalculator.CalculateDistanceKm(
                    startLat,
                    startLng,
                    attraction.Latitude.Value,
                    attraction.Longitude.Value);

            if (distance > radiusKm)
            {
                continue;
            }

            results.Add(new AttractionDto
            {
                AttractionId = attraction.AttractionId,
                DistrictId = attraction.DistrictId,
                Name = attraction.Name,
                Description = attraction.Description,
                Category = attraction.Category,
                ImageUrl = attraction.ImageUrl,
                Latitude = attraction.Latitude,
                Longitude = attraction.Longitude,
                DistanceKm = distance,
                DistanceMethod = "Haversine",
                DefaultVisitMinutes =
                    attraction.DefaultVisitMinutes,
                OpeningHours = attraction.OpeningHours,
                HoursSource = attraction.HoursSource,
                VerificationStatus =
                    attraction.VerificationStatus,
                InterestIds = attraction.InterestIds
            });
        }

        var orderedResults = results
            .OrderBy(x => x.DistanceKm)
            .ThenBy(
                x => x.Name,
                StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.AttractionId)
            .ToArray();

        long offset =
            ((long)request.Page - 1) * request.PageSize;

        var items = offset >= orderedResults.Length
            ? Array.Empty<AttractionDto>()
            : orderedResults
                .Skip((int)offset)
                .Take(request.PageSize)
                .ToArray();

        return new PagedResultDto<AttractionDto>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = orderedResults.Length
        };
    }

    public Task<AttractionDto?> GetByIdAsync(
        Guid attractionId,
        CancellationToken cancellationToken = default)
    {
        if (attractionId == Guid.Empty)
        {
            throw new ValidationException(
                "AttractionId must not be empty.");
        }

        return _attractionRepository.GetByIdAsync(
            attractionId,
            cancellationToken);
    }

    public Task<IReadOnlyList<CatalogueItemDto>> GetDistrictsAsync(
        CancellationToken cancellationToken = default) =>
        _attractionRepository.GetActiveDistrictsAsync(cancellationToken);

    public Task<IReadOnlyList<CatalogueItemDto>> GetInterestsAsync(
        CancellationToken cancellationToken = default) =>
        _attractionRepository.GetActiveInterestsAsync(cancellationToken);
}
