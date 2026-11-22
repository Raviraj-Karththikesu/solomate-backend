using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Database-backed attachment metadata and authorization checks.
///
/// Does not expose internal storage keys or implement
/// production file upload and download.
///
/// Assignment authorization must be rechecked inside
/// the message persistence transaction.
/// </summary>
public sealed class ConnectMeAttachmentRepository :
    IAttachmentRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeMessageRepository _messages;

    public ConnectMeAttachmentRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));

        _messages = new ConnectMeMessageRepository(db);
    }

    private IQueryable<Attachment> Attachments(Guid attachmentId)
    {
        ConnectMeValidator.ValidateId(
            attachmentId, nameof(attachmentId));

        return _db.Attachments
            .AsNoTracking()
            .Where(attachment =>
                attachment.AttachmentId == attachmentId);
    }

    public Task<bool> AttachmentExistsAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        return Attachments(attachmentId)
            .AnyAsync(cancellationToken);
    }

    public Task<bool> IsAttachmentOwnerAsync(
        Guid attachmentId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            userId, nameof(userId));

        return Attachments(attachmentId)
            .AnyAsync(attachment =>
                attachment.UploaderId == userId &&

                _db.Users.Any(user =>
                    user.UserId == userId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler) &&

                _db.Connections.Any(connection =>
                    connection.ConnectionId ==
                        attachment.ConnectionId &&

                    (connection.UserLowId == userId ||
                     connection.UserHighId == userId)),

                cancellationToken);
    }

    public Task<bool> IsAttachmentInConnectionAsync(
        Guid attachmentId,
        Guid connectionId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        return Attachments(attachmentId)
            .AnyAsync(attachment =>
                attachment.ConnectionId == connectionId,
                cancellationToken);
    }

    public Task<bool> IsAttachmentReadyAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        return Attachments(attachmentId)
            .AnyAsync(attachment =>
                attachment.Status == "Ready" &&
                attachment.RevokedAt == null,
                cancellationToken);
    }

    public Task<bool> IsAttachmentAssignedAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        return Attachments(attachmentId)
            .AnyAsync(attachment =>
                attachment.MessageId != null,
                cancellationToken);
    }

    /// <summary>
    /// Supporting metadata-access eligibility check.
    ///
    /// Only ready, non-revoked attachments associated
    /// with an authorized visible message are eligible.
    ///
    /// Unassigned attachments are not eligible for
    /// message attachment retrieval.
    ///
    /// This check is not a complete production
    /// file-download authorization implementation.
    /// </summary>
    public Task<bool> CanAccessAttachmentAsync(
        Guid attachmentId,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        var visibleMessages =
            _messages.VisibleMessages(currentUserId);

        return Attachments(attachmentId)
            .AnyAsync(attachment =>
                attachment.Status == "Ready" &&
                attachment.RevokedAt == null &&
                attachment.MessageId != null &&

                visibleMessages.Any(message =>
                    message.MessageId == attachment.MessageId &&
                    message.ConnectionId ==
                        attachment.ConnectionId),

                cancellationToken);
    }
}
