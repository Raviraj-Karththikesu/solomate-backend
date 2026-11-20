namespace Solo_Mate_backend.Models;

public class Location
{
    public Guid LocationId { get; set; } = Guid.NewGuid();

    public Guid DistrictId { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public bool IsActive { get; set; }
}
