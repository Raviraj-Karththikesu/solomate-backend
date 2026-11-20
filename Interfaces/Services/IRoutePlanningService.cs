using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Services.TripPlanning;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IRoutePlanningService
{
    Task<RouteEstimateResponse> GeneratePreviewAsync(
        RouteEstimateRequest request,
        SchedulingOptions options,
        CancellationToken cancellationToken = default);
}