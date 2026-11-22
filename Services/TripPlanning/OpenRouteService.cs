using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed class OpenRouteService : IRoutingService
{
    private const string BaseUrl =
        "https://api.heigit.org/openrouteservice/v2/directions";

    private const string ProviderName =
        "OpenRouteService";

    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public OpenRouteService(
        HttpClient httpClient,
        IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<RouteEstimateResponse> ComputeAsync(
        PublicRouteWaypoint origin,
        PublicRouteWaypoint destination,
        IReadOnlyList<PublicRouteWaypoint> intermediateStops,
        string travelMode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(intermediateStops);

        string mode = travelMode?
            .Trim()
            .ToUpperInvariant() ?? string.Empty;

        if (mode != "DRIVE")
        {
            throw new ValidationException(
                "Only DRIVE mode is enabled currently.");
        }

        if (intermediateStops.Count > 48)
        {
            throw new ValidationException(
                "Maximum 50 total waypoints are supported.");
        }

        var waypoints = new List<PublicRouteWaypoint>
        {
            origin
        };

        waypoints.AddRange(intermediateStops);
        waypoints.Add(destination);

        foreach (var point in waypoints)
        {
            if (point is null ||
                !DistanceCalculator.IsValidCoordinates(
                    point.Latitude,
                    point.Longitude))
            {
                throw new ValidationException(
                    "Invalid route coordinates.");
            }
        }

        string? apiKey =
            _configuration["OpenRouteService:ApiKey"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return Unavailable(
                mode,
                waypoints,
                "OpenRouteService API key is not configured.");
        }

        var coordinates = waypoints
            .Select(point => new[]
            {
                point.Longitude,
                point.Latitude
            })
            .ToArray();

        var payload = new
        {
            coordinates = coordinates,
            instructions = false,
            geometry = true,
            elevation = false,
            units = "m"
        };

        using var timeout =
            CancellationTokenSource
                .CreateLinkedTokenSource(
                    cancellationToken);

        timeout.CancelAfter(
            TimeSpan.FromSeconds(20));

        try
        {
            using var request =
                new HttpRequestMessage(
                    HttpMethod.Post,
                    $"{BaseUrl}/driving-car/json");

            request.Headers.Add(
                "Authorization",
                apiKey.Trim());

            request.Content =
                JsonContent.Create(payload);

            using var response =
                await _httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeout.Token);

            if (!response.IsSuccessStatusCode)
            {
                string warning =
                    (int)response.StatusCode switch
                    {
                        401 or 403 =>
                            "Routing API authorization failed.",

                        429 =>
                            "Routing API usage limit reached.",

                        _ =>
                            $"Routing provider returned HTTP " +
                            $"{(int)response.StatusCode}."
                    };

                return Unavailable(
                    mode,
                    waypoints,
                    warning);
            }

            using var stream =
                await response.Content
                    .ReadAsStreamAsync(timeout.Token);

            using var document =
                await JsonDocument.ParseAsync(
                    stream,
                    cancellationToken: timeout.Token);

            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty(
                    "routes", out var routes) ||
                routes.ValueKind != JsonValueKind.Array ||
                routes.GetArrayLength() == 0)
            {
                return Unavailable(
                    mode,
                    waypoints,
                    "No route was returned.");
            }

            return ParseRoute(
                routes[0],
                mode,
                waypoints);
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            return Unavailable(
                mode,
                waypoints,
                "Routing request timed out.");
        }
        catch (HttpRequestException)
        {
            return Unavailable(
                mode,
                waypoints,
                "Routing provider is unavailable.");
        }
        catch (IOException)
        {
            return Unavailable(
                mode,
                waypoints,
                "Unable to read routing response.");
        }
        catch (JsonException)
        {
            return Unavailable(
                mode,
                waypoints,
                "Invalid routing provider response.");
        }
    }

    private static RouteEstimateResponse ParseRoute(
        JsonElement route,
        string mode,
        IReadOnlyList<PublicRouteWaypoint> waypoints)
    {
        if (route.ValueKind != JsonValueKind.Object ||
            !route.TryGetProperty(
                "segments", out var segments) ||
            segments.ValueKind != JsonValueKind.Array ||
            segments.GetArrayLength() != waypoints.Count - 1)
        {
            return Unavailable(
                mode,
                waypoints,
                "Incomplete route segments.");
        }

        var legs = new List<RouteLegDto>();

        for (int index = 0;
             index < segments.GetArrayLength();
             index++)
        {
            var segment = segments[index];

            long? distance =
                ReadMeasurement(segment, "distance");

            long? duration =
                ReadMeasurement(segment, "duration");

            bool available =
                distance.HasValue &&
                duration.HasValue;

            legs.Add(new RouteLegDto
            {
                LegNumber = index + 1,

                FromAttractionId =
                    waypoints[index].AttractionId,

                ToAttractionId =
                    waypoints[index + 1].AttractionId,

                DistanceMeters = distance,

                DurationSeconds = duration,

                Status = available
                    ? "Available"
                    : "Unavailable"
            });
        }

        bool allAvailable =
            legs.All(x => x.Status == "Available");

        bool anyAvailable =
            legs.Any(x => x.Status == "Available");

        string? polyline = null;

        if (allAvailable &&
            route.TryGetProperty(
                "geometry", out var geometry) &&
            geometry.ValueKind == JsonValueKind.String)
        {
            polyline = geometry.GetString();
        }

        return new RouteEstimateResponse
        {
            RouteStatus = allAvailable
                ? "Available"
                : anyAvailable
                    ? "Partial"
                    : "Unavailable",

            TravelMode = mode,

            Source = ProviderName,

            DistanceMeters = allAvailable
                ? legs.Sum(x => x.DistanceMeters!.Value)
                : null,

            DurationSeconds = allAvailable
                ? legs.Sum(x => x.DurationSeconds!.Value)
                : null,

            EncodedPolyline = polyline,

            LegResults = legs.ToArray(),

            Warnings = allAvailable
                ? new[]
                {
                    "Travel durations are estimates.",
                    "No live traffic information included."
                }
                : new[]
                {
                    "One or more route segments are unavailable."
                },

            CalculatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    private static long? ReadMeasurement(
        JsonElement element,
        string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(
                propertyName, out var property) ||
            property.ValueKind != JsonValueKind.Number ||
            !property.TryGetDouble(out double value) ||
            !double.IsFinite(value) ||
            value < 0 ||
            value > int.MaxValue)
        {
            return null;
        }

        return (long)Math.Ceiling(value);
    }

    private static RouteEstimateResponse Unavailable(
        string mode,
        IReadOnlyList<PublicRouteWaypoint> waypoints,
        string warning)
    {
        var legs = new List<RouteLegDto>();

        for (int index = 0;
             index < waypoints.Count - 1;
             index++)
        {
            legs.Add(new RouteLegDto
            {
                LegNumber = index + 1,

                FromAttractionId =
                    waypoints[index].AttractionId,

                ToAttractionId =
                    waypoints[index + 1].AttractionId,

                Status = "Unavailable"
            });
        }

        return new RouteEstimateResponse
        {
            RouteStatus = "Unavailable",

            TravelMode = mode,

            Source = ProviderName,

            DistanceMeters = null,

            DurationSeconds = null,

            EncodedPolyline = null,

            LegResults = legs.ToArray(),

            Warnings = new[] { warning },

            CalculatedAtUtc = DateTimeOffset.UtcNow
        };
    }
}
