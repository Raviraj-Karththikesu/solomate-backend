namespace Solo_Mate_backend.Services.HelpMe.Location;

public static class HaversineDistanceCalculator
{
    private const double EarthRadiusKm = 6371.0088;

    public static double CalculateDistanceKm(
        GeoCoordinate origin,
        GeoCoordinate destination)
    {
        ArgumentNullException.ThrowIfNull(origin);

        ArgumentNullException.ThrowIfNull(destination);

        var latitude1 =
            ToRadians(origin.Latitude);

        var latitude2 =
            ToRadians(destination.Latitude);

        var latitudeDifference =
            latitude2 - latitude1;

        var longitudeDifference =
            ToRadians(
                destination.Longitude -
                origin.Longitude);

        var sinLatitude =
            Math.Sin(latitudeDifference / 2);

        var sinLongitude =
            Math.Sin(longitudeDifference / 2);

        var a =
            sinLatitude * sinLatitude +
            Math.Cos(latitude1) *
            Math.Cos(latitude2) *
            sinLongitude * sinLongitude;

        // Protect against floating-point rounding errors.
        a = Math.Clamp(a, 0.0, 1.0);

        var centralAngle =
            2 * Math.Atan2(
                Math.Sqrt(a),
                Math.Sqrt(1 - a));

        return EarthRadiusKm * centralAngle;
    }

    public static bool IsWithinRadius(
        GeoCoordinate origin,
        GeoCoordinate destination,
        double radiusKm)
    {
        if (!double.IsFinite(radiusKm) ||
            radiusKm <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(radiusKm));
        }

        return CalculateDistanceKm(
                   origin,
                   destination) <= radiusKm;
    }

    private static double ToRadians(double degrees)
    {
        return degrees * Math.PI / 180.0;
    }
}
