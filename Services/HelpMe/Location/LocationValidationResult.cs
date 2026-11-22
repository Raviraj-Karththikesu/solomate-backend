namespace Solo_Mate_backend.Services.HelpMe.Location;

public sealed class LocationValidationResult
{
    internal LocationValidationResult(
        IEnumerable<LocationValidationFailure> failures,
        GeoCoordinate? coordinate)
    {
        ArgumentNullException.ThrowIfNull(failures);

        Failures = Array.AsReadOnly(
            failures.Distinct().ToArray());

        Coordinate = Failures.Count == 0
            ? coordinate
            : null;
    }

    public IReadOnlyList<LocationValidationFailure> Failures
    {
        get;
    }

    public GeoCoordinate? Coordinate { get; }

    public bool IsValid =>
        Failures.Count == 0 &&
        Coordinate is not null;
}
