namespace Solo_Mate_backend.DTOs.ConnectMe;

/// <summary>
/// A read-only snapshot of a trip the sender chose to share in a chat.
/// Built by the server from the sender's own trip at send time and stored
/// in the message; private notes and unrelated trips are never included.
/// </summary>
public sealed class TripSharePayloadDto
{
    public Guid TripId { get; init; }

    public string Title { get; init; } = string.Empty;

    public string? DistrictName { get; init; }

    public DateOnly StartDate { get; init; }

    public DateOnly EndDate { get; init; }

    public int PlaceCount { get; init; }

    public List<TripShareDayDto> Days { get; init; } = new();
}

public sealed class TripShareDayDto
{
    public int DayNumber { get; init; }

    public DateOnly Date { get; init; }

    public List<TripSharePlaceDto> Places { get; init; } = new();
}

public sealed class TripSharePlaceDto
{
    public Guid AttractionId { get; init; }

    public string Name { get; init; } = string.Empty;

    public int VisitMinutes { get; init; }

    public DateTimeOffset? PlannedArrivalUtc { get; init; }
}
