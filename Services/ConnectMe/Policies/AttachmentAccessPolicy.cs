using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class AttachmentAccessPolicy
{
    private readonly IAttachmentRepository _attachmentRepository;
    private readonly IMessageRepository _messageRepository;
    private readonly IConnectionRequestRepository _accountRepository;

    public AttachmentAccessPolicy(
        IAttachmentRepository attachmentRepository,
        IMessageRepository messageRepository,
        IConnectionRequestRepository accountRepository)
    {
        _attachmentRepository = attachmentRepository
            ?? throw new ArgumentNullException(
                nameof(attachmentRepository));

        _messageRepository = messageRepository
            ?? throw new ArgumentNullException(
                nameof(messageRepository));

        _accountRepository = accountRepository
            ?? throw new ArgumentNullException(nameof(accountRepository));
    }

    public async Task ValidateAttachmentAssignmentAsync(
        Guid currentUserId,
        Guid connectionId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        if (!await _accountRepository.IsActiveTravelerAsync(
            currentUserId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        ConnectMeValidator.ValidateId(
            attachmentId, nameof(attachmentId));

        if (!await _messageRepository
            .IsConnectionParticipantAsync(
                connectionId,
                currentUserId,
                cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Conversation access denied.");
        }

        if (await _messageRepository
            .HasBlockInConnectionAsync(
                connectionId,
                cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Messaging is unavailable for this conversation.");
        }

        if (!await _messageRepository
            .IsConnectionActiveAsync(
                connectionId,
                cancellationToken))
        {
            throw new ValidationException(
                "An active connection is required.");
        }

        if (!await _attachmentRepository
            .AttachmentExistsAsync(
                attachmentId,
                cancellationToken))
        {
            throw new ValidationException(
                "Attachment is unavailable.");
        }

        if (!await _attachmentRepository
            .IsAttachmentOwnerAsync(
                attachmentId,
                currentUserId,
                cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Attachment access denied.");
        }

        if (!await _attachmentRepository
            .IsAttachmentInConnectionAsync(
                attachmentId,
                connectionId,
                cancellationToken))
        {
            throw new ValidationException(
                "Attachment is unavailable for this conversation.");
        }

        if (!await _attachmentRepository
            .IsAttachmentReadyAsync(
                attachmentId,
                cancellationToken))
        {
            throw new ValidationException(
                "Attachment is not ready.");
        }

        if (await _attachmentRepository
            .IsAttachmentAssignedAsync(
                attachmentId,
                cancellationToken))
        {
            throw new ValidationException(
                "Attachment is already assigned to a message.");
        }
    }

    public async Task ValidateDownloadAccessAsync(
        Guid currentUserId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        if (!await _accountRepository.IsActiveTravelerAsync(
            currentUserId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        ConnectMeValidator.ValidateId(
            attachmentId, nameof(attachmentId));

        if (!await _attachmentRepository
            .CanAccessAttachmentAsync(
                attachmentId,
                currentUserId,
                cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Attachment access denied.");
        }

        if (!await _attachmentRepository
            .IsAttachmentReadyAsync(
                attachmentId,
                cancellationToken))
        {
            throw new ValidationException(
                "Attachment is unavailable.");
        }
    }
}