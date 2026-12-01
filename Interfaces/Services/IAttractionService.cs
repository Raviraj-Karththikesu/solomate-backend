using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IAttractionService
{
    Task<PagedResultDto<AttractionDto>> SearchAsync(
        AttractionSearchRequest request,
        CancellationToken cancellationToken = default);

    Task<AttractionDto?> GetByIdAsync(
        Guid attractionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogueItemDto>> GetDistrictsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogueItemDto>> GetInterestsAsync(
        CancellationToken cancellationToken = default);
}
