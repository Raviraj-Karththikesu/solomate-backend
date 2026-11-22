namespace Solo_Mate_backend.Services.HelpMe.Location;

public static class LocationValidationPolicy
{
    public static LocationValidationResult Validate(
        double? latitude,
        double? longitude,
        DateTimeOffset? capturedAt,
        bool hasLocationConsent,
        DateTimeOffset now,
        TimeSpan maximumLocationAge)
    {
        if (maximumLocationAge <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumLocationAge));
        }

        var failures =
            new List<LocationValidationFailure>();

        if (!hasLocationConsent)
        {
            failures.Add(
                LocationValidationFailure.ConsentRequired);
        }

        if (!latitude.HasValue &&
            !longitude.HasValue)
        {
            failures.Add(
                LocationValidationFailure.CoordinatesMissing);
        }
        else if (
            latitude.HasValue != longitude.HasValue)
        {
            failures.Add(
                LocationValidationFailure
                    .IncompleteCoordinatePair);
        }

        if (latitude.HasValue &&
            (!double.IsFinite(latitude.Value) ||
             latitude.Value < -90 ||
             latitude.Value > 90))
        {
            failures.Add(
                LocationValidationFailure.InvalidLatitude);
        }

        if (longitude.HasValue &&
            (!double.IsFinite(longitude.Value) ||
             longitude.Value < -180 ||
             longitude.Value > 180))
        {
            failures.Add(
                LocationValidationFailure.InvalidLongitude);
        }

        if (!capturedAt.HasValue)
        {
            failures.Add(
                LocationValidationFailure.TimestampMissing);
        }
        else if (capturedAt.Value > now)
        {
            failures.Add(
                LocationValidationFailure.FutureTimestamp);
        }
        else if (
            now - capturedAt.Value >
            maximumLocationAge)
        {
            failures.Add(
                LocationValidationFailure.StaleLocation);
        }

        if (failures.Count > 0)
        {
            return new LocationValidationResult(
                failures,
                null);
        }

        var coordinate = new GeoCoordinate(
            latitude!.Value,
            longitude!.Value);

        return new LocationValidationResult(
            failures,
            coordinate);
    }
}
