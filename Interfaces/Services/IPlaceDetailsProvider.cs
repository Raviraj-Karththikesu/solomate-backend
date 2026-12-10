namespace Solo_Mate_backend.Interfaces.Services;

/// <summary>Provider-sourced place data. Status is "Available" only when the provider returned it.</summary>
public sealed record PlaceAttribution(string Provider, string? ProviderUri);

public sealed record PlacePhoto(string Name, IReadOnlyList<PlaceAttribution> Authors);

public sealed record PlaceDetailsResult
{
    public required string Status { get; init; }
    public required string Source { get; init; }
    public string? PlaceId { get; init; }
    public string? DisplayName { get; init; }
    public string? FormattedAddress { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public string? GoogleMapsUri { get; init; }
    public PlacePhoto? Photo { get; init; }
    public double? Rating { get; init; }
    public int? UserRatingCount { get; init; }
    public string? BusinessStatus { get; init; }
    public IReadOnlyList<PlaceAttribution> Attributions { get; init; } = Array.Empty<PlaceAttribution>();
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    public DateTimeOffset RetrievedAtUtc { get; init; }
}

public sealed record PlaceSearchResult
{
    public string? NextPageToken { get; init; }
    public required string Status { get; init; }
    public required string Source { get; init; }
    public IReadOnlyList<PlaceDetailsResult> Places { get; init; } = Array.Empty<PlaceDetailsResult>();
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    public DateTimeOffset RetrievedAtUtc { get; init; }
}

/// <summary>
/// Place lookup for catalogue curation and attraction details (Google Places API (New)).
/// Never fabricates places, coordinates or addresses: failures return Status "Unavailable".
/// </summary>
public interface IPlaceDetailsProvider
{
    Task<PlaceDetailsResult> GetPlaceAsync(string placeId, CancellationToken cancellationToken = default);

    Task<PlaceSearchResult> SearchTextAsync(string textQuery, double? biasLatitude, double? biasLongitude,
        double? biasRadiusMeters, CancellationToken cancellationToken = default);

    Task<string?> GetPhotoUriAsync(string photoName, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    // Separate method preserves the existing provider/test contract.
    Task<PlaceSearchResult> SearchPageAsync(string textQuery, double latitude, double longitude,
        double radiusMeters, string? pageToken, CancellationToken cancellationToken = default) =>
        pageToken is null ? SearchTextAsync(textQuery, latitude, longitude, radiusMeters, cancellationToken)
        : Task.FromResult(new PlaceSearchResult { Status = "Unavailable", Source = "Provider", Warnings = new[] { "Pagination is not supported." } });
}
