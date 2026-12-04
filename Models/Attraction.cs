namespace Solo_Mate_backend.Models;

public class Attraction
{
    public Guid AttractionId { get; set; } = Guid.NewGuid();

    public Guid DistrictId { get; set; }

    public string Name { get; set; } = string.Empty;

    // External reference records contain no Google-sourced catalogue content.
    public string? GooglePlaceId { get; set; }

    public string? Description { get; set; }

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    public int? DefaultVisitMinutes { get; set; }

    public string? HoursSource { get; set; }

    public bool IsActive { get; set; }
}
