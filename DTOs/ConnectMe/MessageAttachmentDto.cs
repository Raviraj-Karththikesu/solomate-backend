using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class MessageAttachmentDto
{
    public Guid AttachmentId { get; init; }

    public string OriginalName { get; init; } = string.Empty;

    public string MimeType { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string Status { get; init; } = string.Empty;
}