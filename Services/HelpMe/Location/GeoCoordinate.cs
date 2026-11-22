namespace Solo_Mate_backend.Services.HelpMe.Location;

public sealed record GeoCoordinate
{
    public double Latitude { get; }

    public double Longitude { get; }

    public GeoCoordinate(
        double latitude,
        double longitude)
    {
        if (!double.IsFinite(latitude) ||
            latitude < -90 ||
            latitude > 90)
        {
            throw new ArgumentOutOfRangeException(
                nameof(latitude));
        }

        if (!double.IsFinite(longitude) ||
            longitude < -180 ||
            longitude > 180)
        {
            throw new ArgumentOutOfRangeException(
                nameof(longitude));
        }

        Latitude = latitude;

        Longitude = longitude;
    }
}
