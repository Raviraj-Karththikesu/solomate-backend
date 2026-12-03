using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ServiceProviders;

namespace Solo_Mate_backend.Services.ConnectMe;

/// <summary>Chat attachment limits, from ConnectMe:Attachments. Absent configuration means uploads are off.</summary>
public sealed class ChatAttachmentPolicy
{
    public static readonly ChatAttachmentPolicy NotConfigured = new();

    private ChatAttachmentPolicy() { }

    public ChatAttachmentPolicy(long maxImageBytes, long maxPdfBytes, int maxUnsentPerHour)
    {
        if (maxImageBytes is < 1 or > 50 * 1024 * 1024 || maxPdfBytes is < 1 or > 50 * 1024 * 1024)
            throw new InvalidOperationException("Attachment size limits must be between 1 byte and 50 MB.");
        if (maxUnsentPerHour is < 1 or > 200)
            throw new InvalidOperationException("The unsent-attachment limit must be 1-200.");

        IsConfigured = true;
        MaxImageBytes = maxImageBytes;
        MaxPdfBytes = maxPdfBytes;
        MaxUnsentPerHour = maxUnsentPerHour;
    }

    public bool IsConfigured { get; }
    public long MaxImageBytes { get; }
    public long MaxPdfBytes { get; }
    public int MaxUnsentPerHour { get; }

    public static readonly IReadOnlySet<string> ImageTypes =
        new HashSet<string>(["image/png", "image/jpeg", "image/webp"], StringComparer.Ordinal);

    public static readonly IReadOnlySet<string> PdfTypes =
        new HashSet<string>(["application/pdf"], StringComparer.Ordinal);

    public static ChatAttachmentPolicy FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("ConnectMe:Attachments");
        if (!section.Exists())
        {
            return NotConfigured;
        }

        long Required(string key) => section.GetValue<long?>(key)
            ?? throw new InvalidOperationException("ConnectMe:Attachments:" + key + " is required.");

        return new ChatAttachmentPolicy(
            Required("MaxImageBytes"), Required("MaxPdfBytes"), (int)Required("MaxUnsentPerHour"));
    }
}

/// <summary>A refusal with the HTTP status the API should answer.</summary>
public sealed class ChatAttachmentException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

/// <summary>An opened attachment ready to stream to an authorized participant.</summary>
public sealed record ChatAttachmentContent(Stream Content, string MimeType, string FileName);

public interface IChatAttachmentService
{
    Task<MessageAttachmentDto> UploadAsync(
        Guid actorId, Guid connectionId, string kind, ProviderUpload upload, CancellationToken ct);

    Task<ChatAttachmentContent> OpenAsync(Guid actorId, Guid attachmentId, CancellationToken ct);
}

/// <summary>
/// Photo and PDF uploads for a one-to-one chat. The server decides everything:
/// the uploader must be an active traveler in an active, unblocked connection;
/// size, declared type, extension and file signature are checked; the file goes
/// to private storage under a server-made key; and only the two participants
/// can read it back. The stored object is removed again if the database write fails.
/// </summary>
public sealed class ChatAttachmentService(
    AppDbContext db,
    ChatAttachmentPolicy policy,
    IServiceProvider services,
    ILogger<ChatAttachmentService> logger) : IChatAttachmentService
{
    // Same read-only checks the messaging policies use (these repositories are not DI services).
    private readonly ConnectMeMessageRepository messages = new(db);
    private readonly ConnectMeCoreRepository accounts = new(db);

    private IProviderFileStorage Storage =>
        services.GetService<IProviderFileStorage>() is { IsConfigured: true } storage
            ? storage
            : throw new ChatAttachmentException(503, "File storage is unavailable.");

    private static string CleanName(string? name, string fallback)
    {
        var leaf = Path.GetFileName((name ?? string.Empty).Replace('\\', '/')).Trim();
        var cleaned = new string(leaf.Where(c => !char.IsControl(c)).ToArray());
        if (cleaned.Length == 0)
        {
            return fallback;
        }

        return cleaned.Length > 200 ? cleaned[..200] : cleaned;
    }

    public async Task<MessageAttachmentDto> UploadAsync(
        Guid actorId, Guid connectionId, string kind, ProviderUpload upload, CancellationToken ct)
    {
        if (!policy.IsConfigured)
        {
            throw new ChatAttachmentException(503, "Attachment uploads are not enabled.");
        }

        var storage = Storage;

        if (kind is not ("Image" or "Pdf"))
        {
            throw new ChatAttachmentException(400, "The attachment kind must be Image or Pdf.");
        }

        if (connectionId == Guid.Empty ||
            !await accounts.IsActiveTravelerAsync(actorId, ct) ||
            !await messages.IsConnectionParticipantAsync(connectionId, actorId, ct))
        {
            throw new ChatAttachmentException(403, "Conversation access denied.");
        }

        // Blocking stops uploads in both directions; the connection must still be active.
        if (await messages.HasBlockInConnectionAsync(connectionId, ct) ||
            !await messages.IsConnectionActiveAsync(connectionId, ct))
        {
            throw new ChatAttachmentException(403, "Messaging is unavailable for this conversation.");
        }

        var since = DateTimeOffset.UtcNow.AddHours(-1);
        var unsent = await db.Attachments.AsNoTracking().CountAsync(a =>
            a.UploaderId == actorId && a.MessageId == null && a.RevokedAt == null && a.CreatedAt >= since, ct);
        if (unsent >= policy.MaxUnsentPerHour)
        {
            throw new ChatAttachmentException(429, "Too many unsent attachments. Send or wait before adding more.");
        }

        byte[] bytes;
        string contentType;
        try
        {
            (bytes, contentType) = await ProviderUploadPolicy.ReadVerifiedAsync(
                upload,
                kind == "Image" ? policy.MaxImageBytes : policy.MaxPdfBytes,
                kind == "Image" ? ChatAttachmentPolicy.ImageTypes : ChatAttachmentPolicy.PdfTypes,
                ct);
        }
        catch (ProviderOperationException error)
        {
            throw new ChatAttachmentException(
                error.Error == ProviderOperationError.PayloadTooLarge ? 413
                : error.Error == ProviderOperationError.UnsupportedMediaType ? 415
                : 400,
                error.Message);
        }

        var attachmentId = Guid.NewGuid();
        var key = "chat/" + connectionId.ToString("N") + "/" + attachmentId.ToString("N");

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            await storage.PutAsync(key, stream, contentType, ct);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning("Chat attachment storage write failed: {Error}", error.GetType().Name);
            throw new ChatAttachmentException(503, "File storage is unavailable.");
        }

        try
        {
            var attachment = new Attachment
            {
                AttachmentId = attachmentId,
                UploaderId = actorId,
                ConnectionId = connectionId,
                StorageKey = key,
                OriginalName = CleanName(upload.FileName, kind == "Image" ? "photo" : "document.pdf"),
                MimeType = contentType,
                SizeBytes = bytes.Length,
                Status = "Ready",
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Attachments.Add(attachment);
            await db.SaveChangesAsync(ct);

            return new MessageAttachmentDto
            {
                AttachmentId = attachment.AttachmentId,
                OriginalName = attachment.OriginalName,
                MimeType = attachment.MimeType,
                SizeBytes = attachment.SizeBytes,
                Status = attachment.Status
            };
        }
        catch
        {
            // Never leave an unreferenced object behind.
            try { await storage.DeleteAsync(key, CancellationToken.None); }
            catch (Exception cleanup) { logger.LogWarning("Chat attachment cleanup deferred: {Error}", cleanup.GetType().Name); }
            throw;
        }
    }

    public async Task<ChatAttachmentContent> OpenAsync(Guid actorId, Guid attachmentId, CancellationToken ct)
    {
        var row = await db.Attachments.AsNoTracking()
            .Where(a => a.AttachmentId == attachmentId)
            .Select(a => new
            {
                a.ConnectionId, a.UploaderId, a.MessageId, a.StorageKey, a.MimeType, a.OriginalName, a.Status, a.RevokedAt
            })
            .FirstOrDefaultAsync(ct);

        // One answer for "missing", "not yours" and "revoked": no existence leak.
        if (row is null ||
            row.Status != "Ready" ||
            row.RevokedAt.HasValue ||
            !await accounts.IsActiveTravelerAsync(actorId, ct) ||
            !await messages.IsConnectionParticipantAsync(row.ConnectionId, actorId, ct) ||
            // The recipient may read it only once it was sent; the uploader may preview their own unsent file.
            (row.MessageId is null && row.UploaderId != actorId))
        {
            throw new ChatAttachmentException(404, "Attachment not found.");
        }

        var reader = services.GetService<IProviderFileReader>()
            ?? throw new ChatAttachmentException(503, "File storage is unavailable.");
        var stream = await reader.OpenReadAsync(row.StorageKey, ct)
            ?? throw new ChatAttachmentException(404, "Attachment not found.");

        return new ChatAttachmentContent(stream, row.MimeType, row.OriginalName);
    }
}
