namespace Solo_Mate_backend.Models;

/// <summary>
/// A photo of a catalogue place, uploaded by an administrator. The file lives
/// in private storage under a server-generated key; clients read it through
/// GET /api/v1/attractions/{id}/photos/{mediaId}.
/// </summary>
public class AttractionMedia
{
    public Guid MediaId { get; set; } = Guid.NewGuid();

    public Guid AttractionId { get; set; }

    public string StorageKey { get; set; } = string.Empty;

    public string MediaType { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
