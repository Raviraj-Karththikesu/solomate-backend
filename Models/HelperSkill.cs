namespace Solo_Mate_backend.Models;

public class HelperSkill
{
    public Guid HelperUserId { get; set; }

    public string CategoryCode { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
