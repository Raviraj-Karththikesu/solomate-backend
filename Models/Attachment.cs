namespace Solo_Mate_backend.Models;

public class Attachment
{
    public Guid AttachmentId { get; set; } = Guid.NewGuid();

    public Guid? MessageId { get; set; }

    public Guid UploaderId { get; set; }

    public Guid ConnectionId { get; set; }

    public string StorageKey { get; set; } = string.Empty;

    public string OriginalName { get; set; } = string.Empty;

    public string MimeType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public string Status { get; set; } = "Pending";

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? RevokedAt { get; set; }
}
