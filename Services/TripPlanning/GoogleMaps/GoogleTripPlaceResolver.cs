using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Services;
namespace Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

internal static class GoogleTripPlaceResolver
{
    internal static async Task<AttractionDto?> ResolveAsync(IPlaceDetailsProvider? provider,
        Guid districtId, Guid attractionId, string placeId, CancellationToken ct)
    {
        if (provider is null || !GoogleDraftReference.IsValidPlaceId(placeId) ||
            GoogleDraftReference.Create(districtId, placeId) != attractionId) return null;
        var place = await provider.GetPlaceAsync(placeId, ct);
        if (place.Status != "Available" || !string.Equals(place.PlaceId, placeId, StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(place.DisplayName) || place.Latitude is not double lat ||
            place.Longitude is not double lng || !DistanceCalculator.IsValidCoordinates(lat, lng)) return null;
        return new AttractionDto { AttractionId = attractionId, DistrictId = districtId,
            Name = place.DisplayName!, GooglePlaceId = placeId, Latitude = lat, Longitude = lng,
            Address = place.FormattedAddress, Photo = place.Photo, Attributions = place.Attributions };
    }
}
