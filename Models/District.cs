namespace Solo_Mate_backend.Models;

public class District
{
    public Guid DistrictId { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }
}
