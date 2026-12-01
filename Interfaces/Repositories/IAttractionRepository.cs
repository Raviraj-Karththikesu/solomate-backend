using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAttractionRepository
{
    Task<IReadOnlyList<AttractionDto>>
        GetCandidatesAsync(
            Guid districtId,
            IReadOnlyCollection<Guid> interestIds,
            string? search,
            CancellationToken cancellationToken = default);

    Task<AttractionDto?> GetByIdAsync(
        Guid attractionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogueItemDto>> GetActiveDistrictsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogueItemDto>> GetActiveInterestsAsync(
        CancellationToken cancellationToken = default);
}
