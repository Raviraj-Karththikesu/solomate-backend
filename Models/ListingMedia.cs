namespace Solo_Mate_backend.Models;

public class ListingMedia
{
    public Guid MediaId { get; set; } = Guid.NewGuid();

    public Guid ListingId { get; set; }

    public string StorageKey { get; set; } = string.Empty;

    public string MediaType { get; set; } = string.Empty;

    public int SortOrder { get; set; }
}
