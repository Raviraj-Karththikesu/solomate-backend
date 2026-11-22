using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Repositories;

public sealed record TripCatalogueValidationResult(
    bool DistrictExists,
    IReadOnlyList<Guid> InvalidAttractionIds,
    IReadOnlyList<Guid> InvalidInterestIds);

public interface ITripWriteCatalogueRepository
{
    Task<TripCatalogueValidationResult> ValidateAsync(
        Guid districtId,
        IReadOnlyCollection<Guid> attractionIds,
        IReadOnlyCollection<Guid> interestIds,
        CancellationToken cancellationToken = default);
}
