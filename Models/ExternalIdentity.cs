namespace Solo_Mate_backend.Models;

public class ExternalIdentity
{
    public Guid IdentityId { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string ProviderSubject { get; set; } = string.Empty;

    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
}
