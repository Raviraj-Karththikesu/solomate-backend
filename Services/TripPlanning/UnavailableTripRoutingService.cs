using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.TripPlanning;

// No network dependency, credentials, fabricated distances or travel times.
public sealed class UnavailableTripRoutingService : IRoutingService
{
    public Task<RouteEstimateResponse> ComputeAsync(
        PublicRouteWaypoint origin,
        PublicRouteWaypoint destination,
        IReadOnlyList<PublicRouteWaypoint> intermediateStops,
        string travelMode,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(intermediateStops);

        string mode = travelMode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (mode != "DRIVE")
        {
            throw new ValidationException("Only DRIVE mode is enabled currently.");
        }
        if (intermediateStops.Count > 48)
        {
            throw new ValidationException("Maximum 50 total waypoints are supported.");
        }

        var waypoints = new List<PublicRouteWaypoint> { origin };
        waypoints.AddRange(intermediateStops);
        waypoints.Add(destination);

        foreach (var point in waypoints)
        {
            if (point is null || !DistanceCalculator.IsValidCoordinates(
                    point.Latitude, point.Longitude))
            {
                throw new ValidationException("Invalid route coordinates.");
            }
        }

        var legs = new List<RouteLegDto>();
        for (int i = 0; i < waypoints.Count - 1; i++)
        {
            legs.Add(new RouteLegDto
            {
                LegNumber = i + 1,
                FromAttractionId = waypoints[i].AttractionId,
                ToAttractionId = waypoints[i + 1].AttractionId,
                DistanceMeters = null,
                DurationSeconds = null,
                Status = "Unavailable"
            });
        }

        return Task.FromResult(new RouteEstimateResponse
        {
            RouteStatus = "Unavailable",
            TravelMode = mode,
            Source = "OpenRouteService",
            DistanceMeters = null,
            DurationSeconds = null,
            EncodedPolyline = null,
            LegResults = legs.ToArray(),
            Warnings = new[] { "Live external routing is disabled pending project lead authorization." },
            CalculatedAtUtc = DateTimeOffset.UtcNow
        });
    }
}
