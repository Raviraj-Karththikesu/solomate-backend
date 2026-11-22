using System;

namespace Solo_Mate_backend.Helpers;

public static class DistanceCalculator
{
    private const double EarthRadiusKm = 6371.0;

    public static bool IsValidCoordinates(
        double latitude,
        double longitude)
    {
        return double.IsFinite(latitude) &&
               double.IsFinite(longitude) &&
               latitude >= -90 &&
               latitude <= 90 &&
               longitude >= -180 &&
               longitude <= 180;
    }

    public static double CalculateDistanceKm(
        double latitude1,
        double longitude1,
        double latitude2,
        double longitude2)
    {
        if (!IsValidCoordinates(latitude1, longitude1))
        {
            throw new ArgumentException(
                "Invalid starting coordinates.");
        }

        if (!IsValidCoordinates(latitude2, longitude2))
        {
            throw new ArgumentException(
                "Invalid destination coordinates.");
        }

        double latitudeDifference =
            ToRadians(latitude2 - latitude1);

        double longitudeDifference =
            ToRadians(longitude2 - longitude1);

        double a =
            Math.Pow(
                Math.Sin(latitudeDifference / 2), 2) +
            Math.Cos(ToRadians(latitude1)) *
            Math.Cos(ToRadians(latitude2)) *
            Math.Pow(
                Math.Sin(longitudeDifference / 2), 2);

        a = Math.Clamp(a, 0.0, 1.0);

        double c = 2 * Math.Atan2(
            Math.Sqrt(a),
            Math.Sqrt(1 - a));

        return EarthRadiusKm * c;
    }

    private static double ToRadians(double degrees)
    {
        return degrees * Math.PI / 180.0;
    }
}
