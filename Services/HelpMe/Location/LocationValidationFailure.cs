namespace Solo_Mate_backend.Services.HelpMe.Location;

public enum LocationValidationFailure
{
    ConsentRequired = 1,
    CoordinatesMissing = 2,
    IncompleteCoordinatePair = 3,
    InvalidLatitude = 4,
    InvalidLongitude = 5,
    TimestampMissing = 6,
    FutureTimestamp = 7,
    StaleLocation = 8
}
