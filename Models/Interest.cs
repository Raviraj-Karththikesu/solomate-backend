namespace Solo_Mate_backend.Models;

public class Interest
{
    public Guid InterestId { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }
}
