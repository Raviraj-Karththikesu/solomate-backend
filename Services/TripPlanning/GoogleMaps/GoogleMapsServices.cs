using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

/// <summary>
/// Approved Google Maps Platform settings. The API key comes only from untracked
/// configuration (user secrets or environment); it is never logged or returned.
/// </summary>
public sealed class GoogleMapsOptions
{
    public const string HttpClientName = "SoloMate.GoogleMaps";
    public const string RoutesEndpoint = "https://routes.googleapis.com/directions/v2:computeRoutes";
    public const string PlacesBase = "https://places.googleapis.com/v1/";
    // computeRoutes accepts at most 25 intermediate waypoints.
    public const int MaximumIntermediates = 25;

    public GoogleMapsOptions(string apiKey, TimeSpan timeout, string languageCode, string regionCode)
    {
        ApiKey = apiKey;
        Timeout = timeout;
        LanguageCode = languageCode;
        RegionCode = regionCode;
    }

    internal string ApiKey { get; }
    public TimeSpan Timeout { get; }
    public string LanguageCode { get; }
    public string RegionCode { get; }
}

/// <summary>
/// Google Routes API (computeRoutes) behind the existing IRoutingService contract
/// (Task 01 section 7.2). Real road distance and duration only; TRAFFIC_UNAWARE
/// (no live traffic); legs kept in the traveler's manual order (no billed waypoint
/// optimization). A missing or failed leg is reported Partial/Unavailable and never totalled.
/// </summary>
public sealed class GoogleRoutesService(IHttpClientFactory httpClients, GoogleMapsOptions options, TimeProvider clock)
    : IRoutingService
{
    public const string ProviderName = "GoogleRoutes";
    private const string FieldMask =
        "routes.distanceMeters,routes.duration,routes.polyline.encodedPolyline,routes.legs.distanceMeters,routes.legs.duration";

    public async Task<RouteEstimateResponse> ComputeAsync(PublicRouteWaypoint origin, PublicRouteWaypoint destination,
        IReadOnlyList<PublicRouteWaypoint> intermediateStops, string travelMode, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(intermediateStops);
        var mode = travelMode?.Trim().ToUpperInvariant() ?? string.Empty;
        // Same app-facing validation as the existing routing adapters.
        if (mode != "DRIVE") throw new ValidationException("Only DRIVE mode is enabled currently.");
        if (intermediateStops.Count > 48) throw new ValidationException("Maximum 50 total waypoints are supported.");

        var waypoints = new List<PublicRouteWaypoint> { origin };
        waypoints.AddRange(intermediateStops);
        waypoints.Add(destination);
        foreach (var point in waypoints)
            if (point is null || !DistanceCalculator.IsValidCoordinates(point.Latitude, point.Longitude))
                throw new ValidationException("Invalid route coordinates.");

        if (intermediateStops.Count > GoogleMapsOptions.MaximumIntermediates)
            return Unavailable(mode, waypoints, "Too many stops for one provider route request (maximum 25 intermediate stops).");

        static object Waypoint(PublicRouteWaypoint p) =>
            new { location = new { latLng = new { latitude = p.Latitude, longitude = p.Longitude } } };
        var body = new
        {
            origin = Waypoint(origin),
            destination = Waypoint(destination),
            intermediates = intermediateStops.Select(Waypoint).ToArray(),
            travelMode = "DRIVE",
            routingPreference = "TRAFFIC_UNAWARE",
            computeAlternativeRoutes = false,
            languageCode = options.LanguageCode,
            units = "METRIC"
        };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, GoogleMapsOptions.RoutesEndpoint)
            {
                Content = JsonContent.Create(body)
            };
            request.Headers.Add("X-Goog-Api-Key", options.ApiKey);
            request.Headers.Add("X-Goog-FieldMask", FieldMask);
            using var response = await httpClients.CreateClient(GoogleMapsOptions.HttpClientName)
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
                return Unavailable(mode, waypoints, GoogleMapsErrors.Describe((int)response.StatusCode, "Routing"));

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
            if (!document.RootElement.TryGetProperty("routes", out var routes) || routes.ValueKind != JsonValueKind.Array ||
                routes.GetArrayLength() == 0)
                return Unavailable(mode, waypoints, "No route was returned for these stops.");
            return Parse(routes[0], mode, waypoints);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Unavailable(mode, waypoints, "Routing request timed out.");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException)
        {
            return Unavailable(mode, waypoints, "Routing provider is unavailable.");
        }
    }

    private RouteEstimateResponse Parse(JsonElement route, string mode, IReadOnlyList<PublicRouteWaypoint> waypoints)
    {
        if (!route.TryGetProperty("legs", out var legsElement) || legsElement.ValueKind != JsonValueKind.Array ||
            legsElement.GetArrayLength() != waypoints.Count - 1)
            return Unavailable(mode, waypoints, "Incomplete route legs.");

        var legs = new List<RouteLegDto>();
        for (var i = 0; i < legsElement.GetArrayLength(); i++)
        {
            var leg = legsElement[i];
            var duration = GoogleMapsJson.ReadDurationSeconds(leg);
            // proto3 JSON omits zero values: a leg with a valid duration and no distanceMeters is 0 m.
            long? distance = duration.HasValue ? GoogleMapsJson.ReadMeters(leg) ?? 0 : null;
            legs.Add(new RouteLegDto
            {
                LegNumber = i + 1, FromAttractionId = waypoints[i].AttractionId, ToAttractionId = waypoints[i + 1].AttractionId,
                DistanceMeters = distance, DurationSeconds = duration,
                Status = duration.HasValue ? "Available" : "Unavailable"
            });
        }

        var all = legs.All(l => l.Status == "Available");
        var any = legs.Any(l => l.Status == "Available");
        string? polyline = null;
        if (all && route.TryGetProperty("polyline", out var line) &&
            line.TryGetProperty("encodedPolyline", out var encoded) && encoded.ValueKind == JsonValueKind.String)
            polyline = encoded.GetString();

        return new RouteEstimateResponse
        {
            RouteStatus = all ? "Available" : any ? "Partial" : "Unavailable",
            TravelMode = mode, Source = ProviderName,
            DistanceMeters = all ? legs.Sum(l => l.DistanceMeters!.Value) : null,
            DurationSeconds = all ? legs.Sum(l => l.DurationSeconds!.Value) : null,
            EncodedPolyline = polyline, LegResults = legs.ToArray(),
            Warnings = all
                ? new[] { "Travel durations are estimates.", "No live traffic information included." }
                : new[] { "One or more route segments are unavailable." },
            CalculatedAtUtc = clock.GetUtcNow()
        };
    }

    private RouteEstimateResponse Unavailable(string mode, IReadOnlyList<PublicRouteWaypoint> waypoints, string warning) => new()
    {
        RouteStatus = "Unavailable", TravelMode = mode, Source = ProviderName,
        LegResults = Enumerable.Range(0, waypoints.Count - 1).Select(i => new RouteLegDto
        {
            LegNumber = i + 1, FromAttractionId = waypoints[i].AttractionId, ToAttractionId = waypoints[i + 1].AttractionId,
            Status = "Unavailable"
        }).ToArray(),
        Warnings = new[] { warning }, CalculatedAtUtc = clock.GetUtcNow()
    };
}

/// <summary>
/// Google Places API (New): Place Details and Text Search with minimal field masks
/// (Essentials-tier fields only). Place IDs may be stored; other content follows Google's
/// caching terms, so results are returned for immediate use and not persisted here.
/// </summary>
public sealed class GooglePlacesService(IHttpClientFactory httpClients, GoogleMapsOptions options, TimeProvider clock)
    : IPlaceDetailsProvider
{
    public const string ProviderName = "GooglePlaces";
    private const string DetailsMask = "id,displayName,formattedAddress,location,googleMapsUri,attributions,photos";
    private const string SearchMask = "places.id,places.displayName,places.formattedAddress,places.location,places.googleMapsUri";

    // One nationwide search, requested only for the Home recommendation strip.
    // Ranking is among the returned candidates, not an exhaustive national ranking.
    public sealed record PopularPlace(string PlaceId, string Name, string? Address,
        double Latitude, double Longitude, double Rating, int ReviewCount,
        string? GoogleMapsUri, PlacePhoto? Photo, string? PhotoMapsUri,
        IReadOnlyList<PlaceAttribution> Attributions);

    public async Task<IReadOnlyList<PopularPlace>?> SearchPopularAsync(CancellationToken cancellationToken)
    {
        var body = new
        {
            textQuery = "tourist attractions in Sri Lanka",
            languageCode = options.LanguageCode,
            regionCode = "LK",
            pageSize = 20,
            includedType = "tourist_attraction",
            strictTypeFiltering = true,
            minRating = 4.0,
            locationRestriction = new { rectangle = new {
                low = new { latitude = 5.85, longitude = 79.5 },
                high = new { latitude = 10.0, longitude = 82.0 }
            } }
        };
        var request = new HttpRequestMessage(HttpMethod.Post, GoogleMapsOptions.PlacesBase + "places:searchText")
        { Content = JsonContent.Create(body) };
        const string mask = SearchMask + ",places.addressComponents,places.rating,places.userRatingCount,places.businessStatus,places.attributions,places.photos";
        var (_, root, _) = await SendAsync(request, mask, cancellationToken);
        using (root)
        {
            if (root is null) return null;
            var results = new List<PopularPlace>();
            if (!root.RootElement.TryGetProperty("places", out var array) || array.ValueKind != JsonValueKind.Array)
                return results;
            foreach (var item in array.EnumerateArray())
            {
                var place = Map(item);
                if (place is null || string.IsNullOrWhiteSpace(place.PlaceId) || string.IsNullOrWhiteSpace(place.DisplayName) ||
                    !place.Latitude.HasValue || !place.Longitude.HasValue || !IsSriLankanPopularPlace(item)) continue;
                if (item.TryGetProperty("businessStatus", out var status) && status.ValueKind == JsonValueKind.String &&
                    status.GetString() is "CLOSED_PERMANENTLY" or "CLOSED_TEMPORARILY") continue;
                if (!item.TryGetProperty("rating", out var r) || r.ValueKind != JsonValueKind.Number ||
                    !r.TryGetDouble(out var rating) || rating < 4 || rating > 5 ||
                    !item.TryGetProperty("userRatingCount", out var c) || c.ValueKind != JsonValueKind.Number ||
                    !c.TryGetInt32(out var count) || count < 1) continue;
                string? photoLink = null;
                if (place.Photo is not null && item.TryGetProperty("photos", out var photos) && photos.ValueKind == JsonValueKind.Array)
                    foreach (var photo in photos.EnumerateArray())
                    {
                        if (photo.ValueKind != JsonValueKind.Object || !photo.TryGetProperty("name", out var name) ||
                            name.ValueKind != JsonValueKind.String || name.GetString() != place.Photo.Name) continue;
                        if (photo.TryGetProperty("googleMapsUri", out var uri) && uri.ValueKind == JsonValueKind.String)
                            photoLink = uri.GetString();
                        break;
                    }
                results.Add(new PopularPlace(place.PlaceId!, place.DisplayName!, place.FormattedAddress,
                    place.Latitude.Value, place.Longitude.Value, rating, count,
                    place.GoogleMapsUri, place.Photo, photoLink, place.Attributions));
            }
            return results.GroupBy(p => p.PlaceId, StringComparer.Ordinal).Select(g => g.First())
                .OrderByDescending(p => p.ReviewCount).ThenByDescending(p => p.Rating)
                .ThenBy(p => p.PlaceId, StringComparer.Ordinal).Take(8).ToArray();
        }
    }

    private static bool IsSriLankanPopularPlace(JsonElement item)
    {
        if (!item.TryGetProperty("addressComponents", out var components) || components.ValueKind != JsonValueKind.Array)
            return false;
        foreach (var component in components.EnumerateArray())
        {
            if (component.ValueKind != JsonValueKind.Object || !component.TryGetProperty("types", out var types) ||
                types.ValueKind != JsonValueKind.Array || !types.EnumerateArray().Any(t => t.ValueKind == JsonValueKind.String && t.GetString() == "country")) continue;
            return component.TryGetProperty("shortText", out var country) && country.ValueKind == JsonValueKind.String && country.GetString() == "LK";
        }
        return false;
    }

    // Rich details are fetched only for an explicitly opened place. Keep the
    // existing discovery, routing and catalogue masks unchanged.
    public async Task<JsonElement?> GetVisitorDetailsAsync(string placeId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(placeId) || placeId.Length > 512 ||
            !placeId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new ValidationException("Invalid place identifier.");

        const string mask = "id,displayName,formattedAddress,primaryTypeDisplayName,googleMapsUri,attributions,photos," +
            "rating,userRatingCount,businessStatus,currentOpeningHours,regularOpeningHours,priceLevel,priceRange," +
            "nationalPhoneNumber,internationalPhoneNumber,websiteUri,accessibilityOptions,editorialSummary,reviews," +
            "dineIn,takeout,delivery,reservable,servesBreakfast,servesLunch,servesDinner,servesVegetarianFood,parkingOptions";
        var url = $"{GoogleMapsOptions.PlacesBase}places/{Uri.EscapeDataString(placeId)}" +
                  $"?languageCode={Uri.EscapeDataString(options.LanguageCode)}&regionCode={Uri.EscapeDataString(options.RegionCode)}";
        var (_, root, _) = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url), mask, cancellationToken);
        using (root)
        {
            if (root is null || root.RootElement.ValueKind != JsonValueKind.Object ||
                !root.RootElement.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String ||
                !string.Equals(id.GetString(), placeId, StringComparison.Ordinal)) return null;
            return root.RootElement.Clone();
        }
    }

    public async Task<PlaceDetailsResult> GetPlaceAsync(string placeId, CancellationToken cancellationToken = default)
    {
        // Place IDs are opaque provider tokens: allow only URL-safe characters.
        if (string.IsNullOrWhiteSpace(placeId) || placeId.Length > 512 ||
            !placeId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new ValidationException("Invalid place identifier.");

        var url = $"{GoogleMapsOptions.PlacesBase}places/{Uri.EscapeDataString(placeId)}" +
                  $"?languageCode={Uri.EscapeDataString(options.LanguageCode)}&regionCode={Uri.EscapeDataString(options.RegionCode)}";
        var (status, root, warning) = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url), DetailsMask, cancellationToken);
        using (root)
        {
            if (root is null) return UnavailablePlace(warning!);
            return Map(root.RootElement) ?? UnavailablePlace("Place details were incomplete.");
        }
    }

    public Task<PlaceSearchResult> SearchTextAsync(string textQuery, double? biasLatitude, double? biasLongitude,
        double? biasRadiusMeters, CancellationToken cancellationToken = default) =>
        SearchCoreAsync(textQuery, biasLatitude, biasLongitude, biasRadiusMeters, null, false, cancellationToken);

    public Task<PlaceSearchResult> SearchPageAsync(string textQuery, double latitude, double longitude,
        double radiusMeters, string? pageToken, CancellationToken cancellationToken = default) =>
        SearchCoreAsync(textQuery, latitude, longitude, radiusMeters, pageToken, true, cancellationToken);

    public Task<PlaceSearchResult> SearchRecommendedAsync(string textQuery, double latitude, double longitude,
        double radiusMeters, string? pageToken, CancellationToken cancellationToken = default) =>
        SearchCoreAsync(textQuery, latitude, longitude, radiusMeters, pageToken, true, cancellationToken, recommended: true);

    private async Task<PlaceSearchResult> SearchCoreAsync(string textQuery, double? biasLatitude, double? biasLongitude,
        double? biasRadiusMeters, string? pageToken, bool paged, CancellationToken cancellationToken, bool recommended = false)
    {
        if (string.IsNullOrWhiteSpace(textQuery) || textQuery.Length > 200)
            throw new ValidationException("Search text must contain 1 to 200 characters.");
        var hasBias = biasLatitude.HasValue || biasLongitude.HasValue || biasRadiusMeters.HasValue;
        if (hasBias && (biasLatitude is not double lat || biasLongitude is not double lon || biasRadiusMeters is not double radius ||
                        !DistanceCalculator.IsValidCoordinates(lat, lon) || !(radius > 0 && radius <= 50000)))
            throw new ValidationException("Location bias requires valid coordinates and a 1-50000 m radius.");

        var body = new Dictionary<string, object>
        {
            ["textQuery"] = textQuery.Trim(), ["languageCode"] = options.LanguageCode, ["regionCode"] = options.RegionCode,
            ["pageSize"] = paged ? 20 : 10
        };
        if (recommended)
        {
            body["minRating"] = 4.0;
            if (textQuery == "tourist attractions")
            {
                body["includedType"] = "tourist_attraction";
                body["strictTypeFiltering"] = true;
            }
        }
        if (!string.IsNullOrWhiteSpace(pageToken)) body["pageToken"] = pageToken;
        // For paginated discovery the rectangle restricts the returned region; the
        // controller then applies the exact circular distance limit. Sri Lanka is
        // far from the poles and the antimeridian.
        if (hasBias && paged)
        {
            var centerLat = biasLatitude!.Value;
            var centerLng = biasLongitude!.Value;
            var dy = biasRadiusMeters!.Value / 110000d;
            var dx = dy / Math.Max(0.01d, Math.Cos(centerLat * Math.PI / 180d));
            body["locationRestriction"] = new
            {
                rectangle = new
                {
                    low = new { latitude = Math.Max(-90d, centerLat - dy), longitude = Math.Max(-180d, centerLng - dx) },
                    high = new { latitude = Math.Min(90d, centerLat + dy), longitude = Math.Min(180d, centerLng + dx) }
                }
            };
        }
        else if (hasBias)
            body["locationBias"] = new
            {
                circle = new { center = new { latitude = biasLatitude, longitude = biasLongitude }, radius = biasRadiusMeters }
            };
        var request = new HttpRequestMessage(HttpMethod.Post, GoogleMapsOptions.PlacesBase + "places:searchText")
        {
            Content = JsonContent.Create(body)
        };
        var mask = paged ? SearchMask + ",places.attributions,places.photos,nextPageToken" : SearchMask;
        if (recommended) mask += ",places.rating,places.userRatingCount,places.businessStatus";
        var (status, root, warning) = await SendAsync(request, mask, cancellationToken);
        using (root)
        {
            if (root is null)
                return new PlaceSearchResult { Status = "Unavailable", Source = ProviderName, Warnings = new[] { warning! }, RetrievedAtUtc = clock.GetUtcNow() };
            var places = root.RootElement.TryGetProperty("places", out var array) && array.ValueKind == JsonValueKind.Array
                ? array.EnumerateArray().Select(Map).OfType<PlaceDetailsResult>().ToList()
                : new List<PlaceDetailsResult>();
            return new PlaceSearchResult
            {
                // An empty result is a real provider answer, not a failure.
                Status = "Available", Source = ProviderName, Places = places, RetrievedAtUtc = clock.GetUtcNow(),
                NextPageToken = paged && root.RootElement.TryGetProperty("nextPageToken", out var next) && next.ValueKind == JsonValueKind.String ? next.GetString() : null,
                Warnings = places.Count == 0 ? new[] { "No matching places were found." } : Array.Empty<string>()
            };
        }
    }

    private async Task<(int Status, JsonDocument? Root, string? Warning)> SendAsync(HttpRequestMessage request, string fieldMask,
        CancellationToken cancellationToken)
    {
        using (request)
        {
            request.Headers.Add("X-Goog-Api-Key", options.ApiKey);
            if (!string.IsNullOrEmpty(fieldMask)) request.Headers.Add("X-Goog-FieldMask", fieldMask);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(options.Timeout);
            try
            {
                using var response = await httpClients.CreateClient(GoogleMapsOptions.HttpClientName)
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                if (!response.IsSuccessStatusCode)
                    return ((int)response.StatusCode, null, GoogleMapsErrors.Describe((int)response.StatusCode, "Places"));
                await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
                return (200, await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token), null);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return (0, null, "Places request timed out.");
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException)
            {
                return (0, null, "Places provider is unavailable.");
            }
        }
    }

    private PlaceDetailsResult? Map(JsonElement place)
    {
        if (place.ValueKind != JsonValueKind.Object || !place.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String ||
            !place.TryGetProperty("location", out var location) ||
            !location.TryGetProperty("latitude", out var lat) || !lat.TryGetDouble(out var latitude) ||
            !location.TryGetProperty("longitude", out var lon) || !lon.TryGetDouble(out var longitude) ||
            !DistanceCalculator.IsValidCoordinates(latitude, longitude))
            return null;
        string? name = place.TryGetProperty("displayName", out var display) && display.TryGetProperty("text", out var text)
            ? text.GetString() : null;
        return new PlaceDetailsResult
        {
            Status = "Available", Source = ProviderName, PlaceId = id.GetString(), DisplayName = name,
            FormattedAddress = place.TryGetProperty("formattedAddress", out var address) ? address.GetString() : null,
            Latitude = latitude, Longitude = longitude,
            GoogleMapsUri = place.TryGetProperty("googleMapsUri", out var uri) ? uri.GetString() : null,
            Attributions = ReadAttributions(place),
            Photo = ReadPhoto(place),
            Rating = place.TryGetProperty("rating", out var rating) && rating.ValueKind == JsonValueKind.Number && rating.TryGetDouble(out var score) ? score : null,
            UserRatingCount = place.TryGetProperty("userRatingCount", out var count) && count.ValueKind == JsonValueKind.Number && count.TryGetInt32(out var reviews) ? reviews : null,
            BusinessStatus = place.TryGetProperty("businessStatus", out var status) && status.ValueKind == JsonValueKind.String ? status.GetString() : null,
            RetrievedAtUtc = clock.GetUtcNow()
        };
    }

    private static PlacePhoto? ReadPhoto(JsonElement place)
    {
        if (!place.TryGetProperty("photos", out var photos) || photos.ValueKind != JsonValueKind.Array)
            return null;
        foreach (var photo in photos.EnumerateArray())
        {
            if (photo.ValueKind != JsonValueKind.Object || !photo.TryGetProperty("name", out var name) ||
                name.ValueKind != JsonValueKind.String || !ValidPhotoName(name.GetString())) continue;
            var authors = new List<PlaceAttribution>();
            if (photo.TryGetProperty("authorAttributions", out var entries) && entries.ValueKind == JsonValueKind.Array)
                foreach (var entry in entries.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("displayName", out var display) ||
                        display.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(display.GetString())) continue;
                    var link = entry.TryGetProperty("uri", out var uri) && uri.ValueKind == JsonValueKind.String ? uri.GetString() : null;
                    authors.Add(new PlaceAttribution(display.GetString()!, link));
                }
            return new PlacePhoto(name.GetString()!, authors);
        }
        return null;
    }

    private static bool ValidPhotoName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 4096) return false;
        var parts = name.Split('/');
        return parts.Length == 4 && parts[0] == "places" && parts[2] == "photos" &&
            parts[1].Length > 0 && parts[3].Length > 0 &&
            parts[1].All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') &&
            parts[3].All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    }

    public async Task<string?> GetPhotoUriAsync(string photoName, CancellationToken cancellationToken = default)
    {
        if (!ValidPhotoName(photoName)) throw new ValidationException("Invalid photo reference.");
        // The API key stays in the server-side header. No storage of Google photo names or bytes.
        var url = GoogleMapsOptions.PlacesBase + photoName + "/media?maxWidthPx=320&maxHeightPx=240&skipHttpRedirect=true";
        var (_, root, _) = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url), "", cancellationToken);
        using (root)
        {
            if (root is null || !root.RootElement.TryGetProperty("photoUri", out var raw) || raw.ValueKind != JsonValueKind.String ||
                !Uri.TryCreate(raw.GetString(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                !(uri.Host.Equals("googleusercontent.com", StringComparison.OrdinalIgnoreCase) ||
                  uri.Host.EndsWith(".googleusercontent.com", StringComparison.OrdinalIgnoreCase) ||
                  uri.Host.EndsWith(".ggpht.com", StringComparison.OrdinalIgnoreCase))) return null;
            return uri.AbsoluteUri;
        }
    }

    private static IReadOnlyList<PlaceAttribution> ReadAttributions(JsonElement place)
    {
        if (!place.TryGetProperty("attributions", out var entries) || entries.ValueKind != JsonValueKind.Array)
            return Array.Empty<PlaceAttribution>();
        var result = new List<PlaceAttribution>();
        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("provider", out var provider) ||
                provider.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(provider.GetString())) continue;
            var link = entry.TryGetProperty("providerUri", out var uri) && uri.ValueKind == JsonValueKind.String ? uri.GetString() : null;
            result.Add(new PlaceAttribution(provider.GetString()!, link));
        }
        return result;
    }

    private PlaceDetailsResult UnavailablePlace(string warning) => new()
    {
        Status = "Unavailable", Source = ProviderName, Warnings = new[] { warning }, RetrievedAtUtc = clock.GetUtcNow()
    };
}

internal static class GoogleMapsErrors
{
    // Sanitized: provider bodies (which can echo request details) are never surfaced.
    public static string Describe(int status, string api) => status switch
    {
        400 => $"{api} request was rejected by the provider.",
        401 or 403 => $"{api} API authorization failed (key, API enablement or billing).",
        404 => $"{api} resource was not found.",
        429 => $"{api} API usage limit reached.",
        _ => $"{api} provider returned HTTP {status}."
    };
}

internal static class GoogleMapsJson
{
    /// <summary>Protobuf Duration JSON, e.g. "1234s" or "12.5s"; rounded up to whole seconds.</summary>
    public static long? ReadDurationSeconds(JsonElement leg)
    {
        if (!leg.TryGetProperty("duration", out var value) || value.ValueKind != JsonValueKind.String) return null;
        var text = value.GetString();
        if (text is null || !text.EndsWith('s') ||
            !double.TryParse(text[..^1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) ||
            !double.IsFinite(seconds) || seconds < 0 || seconds > int.MaxValue)
            return null;
        return (long)Math.Ceiling(seconds);
    }

    public static long? ReadMeters(JsonElement leg) =>
        leg.TryGetProperty("distanceMeters", out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt64(out var meters) && meters >= 0 && meters <= int.MaxValue ? meters : null;
}
