using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;

namespace Solo_Mate_backend.Interfaces.Services;

public sealed record PublicRouteWaypoint(
    double Latitude,
    double Longitude,
    Guid? AttractionId = null);

public interface IRoutingService
{
    Task<RouteEstimateResponse> ComputeAsync(
        PublicRouteWaypoint origin,
        PublicRouteWaypoint destination,
        IReadOnlyList<PublicRouteWaypoint> intermediateStops,
        string travelMode,
        CancellationToken cancellationToken = default);
}
