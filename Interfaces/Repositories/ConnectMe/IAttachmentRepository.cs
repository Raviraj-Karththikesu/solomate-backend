using System;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface IAttachmentRepository
{
    Task<bool> AttachmentExistsAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task<bool> IsAttachmentOwnerAsync(
        Guid attachmentId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> IsAttachmentInConnectionAsync(
        Guid attachmentId,
        Guid connectionId,
        CancellationToken cancellationToken = default);

    Task<bool> IsAttachmentReadyAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task<bool> IsAttachmentAssignedAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task<bool> CanAccessAttachmentAsync(
        Guid attachmentId,
        Guid currentUserId,
        CancellationToken cancellationToken = default);
}