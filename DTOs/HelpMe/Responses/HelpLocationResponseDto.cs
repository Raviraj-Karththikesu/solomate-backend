using Solo_Mate_backend.Services.HelpMe.Location;

namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed class HelpLocationResponseDto
{
    private HelpLocationResponseDto(
        LocationAccessLevel accessLevel,
        string? locationLabel,
        double? latitude,
        double? longitude)
    {
        AccessLevel = accessLevel;
        LocationLabel = locationLabel;
        Latitude = latitude;
        Longitude = longitude;
    }

    public LocationAccessLevel AccessLevel { get; }

    public string? LocationLabel { get; }

    public double? Latitude { get; }

    public double? Longitude { get; }

    public static HelpLocationResponseDto Hidden()
    {
        return new HelpLocationResponseDto(
            LocationAccessLevel.None,
            null,
            null,
            null);
    }

    public static HelpLocationResponseDto Approximate(
        string? approvedCoarseLocationLabel)
    {
        return new HelpLocationResponseDto(
            LocationAccessLevel.Approximate,
            approvedCoarseLocationLabel,
            null,
            null);
    }
}
