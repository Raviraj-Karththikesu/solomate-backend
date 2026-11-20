namespace Solo_Mate_backend.Models;

public class Trip
{
    public Guid TripId { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public Guid DistrictId { get; set; }

    public string Title { get; set; } = string.Empty;

    public Guid? StartLocationId { get; set; }

    public Guid? DestinationLocationId { get; set; }

    public decimal? StartLatitude { get; set; }

    public decimal? StartLongitude { get; set; }

    public decimal? DestinationLatitude { get; set; }

    public decimal? DestinationLongitude { get; set; }

    public string StartLocationSource { get; set; } = string.Empty;

    public string DestinationLocationSource { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public string Status { get; set; } = string.Empty;

    public string TravelMode { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAtUtc { get; set; }
}
