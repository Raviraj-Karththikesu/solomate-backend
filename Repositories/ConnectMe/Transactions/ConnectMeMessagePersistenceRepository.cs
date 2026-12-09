using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.Notifications;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Services.ConnectMe.Security;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe.Transactions;

/// <summary>
/// Checkpoint C2 staged persistent message creation.
/// Supports text, location, contact, reply and
/// image/PDF attachment metadata persistence.
///
/// File upload/download, forwarding and runtime
/// integration remain deferred.
///
/// Actor identity must originate from authenticated
/// server context.
/// </summary>
public sealed class ConnectMeMessagePersistenceRepository
{
    private readonly AppDbContext _db;
    private readonly bool _notificationProducerEnabled;
    private readonly ConnectMeTransactionExecutor _transaction;
    private readonly ConnectMeCoreRepository _authorization;
    private readonly MessageAccessPolicy _accessPolicy;

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public ConnectMeMessagePersistenceRepository(
        AppDbContext db,
        bool notificationProducerEnabled = false)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));

        _notificationProducerEnabled = notificationProducerEnabled;
        _transaction =
            new ConnectMeTransactionExecutor(db);

        _authorization =
            new ConnectMeCoreRepository(db);

        _accessPolicy = new MessageAccessPolicy(
            new ConnectMeMessageRepository(db),
            _authorization);
    }

    private async Task<Connection> LockConnectionAsync(
        Guid actorId,
        Guid connectionId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        if (!await _authorization.IsActiveTravelerAsync(
                actorId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        var connection = await _db.Connections
            .FromSqlInterpolated(
                $@"SELECT *
                   FROM [Connections]
                       WITH (UPDLOCK, HOLDLOCK)
                   WHERE [ConnectionId] = {connectionId}")
            .AsTracking()
            .Where(item =>
                item.UserLowId == actorId ||
                item.UserHighId == actorId)
            .SingleOrDefaultAsync(cancellationToken);

        if (connection is null)
        {
            throw new UnauthorizedAccessException(
                "Conversation access denied.");
        }

        Guid otherUserId =
            connection.UserLowId == actorId
                ? connection.UserHighId
                : connection.UserLowId;

        bool otherActive =
            await _authorization.IsActiveTravelerAsync(
                otherUserId, cancellationToken);

        bool blocked =
            await _authorization.HasBlockBetweenUsersAsync(
                actorId,
                otherUserId,
                cancellationToken);

        ChatAccessValidator.ValidateMessagingAccess(
            actorId,
            connection.UserLowId,
            connection.UserHighId,
            connection.Status == "Active",
            blocked,
            true,
            otherActive);

        return connection;
    }

    public Task<MessageResponseDto?> GetCommittedMessageAsync(
        Guid actorId,
        Guid clientMessageId,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            clientMessageId, nameof(clientMessageId));

        byte[] hash =
            ConnectMeFingerprint.ToDatabaseBytes(
                requestHash);

        return _transaction.ExecuteAsync(
            ct => ReadCommittedAsync(
                actorId,
                clientMessageId,
                hash,
                null,
                ct),
            cancellationToken);
    }

    private async Task<MessageResponseDto?> ReadCommittedAsync(
        Guid actorId,
        Guid clientMessageId,
        byte[] hash,
        Guid? expectedConnectionId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        if (!await _authorization.IsActiveTravelerAsync(
                actorId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        var stored = await _db.Messages
            .AsNoTracking()
            .SingleOrDefaultAsync(message =>
                message.SenderId == actorId &&
                message.ClientMessageId == clientMessageId,
                cancellationToken);

        if (stored is null)
        {
            return null;
        }


        var connection = await _db.Connections
            .AsNoTracking()
            .SingleOrDefaultAsync(item =>
                item.ConnectionId == stored.ConnectionId &&
                (item.UserLowId == actorId ||
                 item.UserHighId == actorId),
                cancellationToken);

        if (connection is null)
        {
            throw new UnauthorizedAccessException(
                "Message replay access denied.");
        }

        Guid otherUserId =
            connection.UserLowId == actorId
                ? connection.UserHighId
                : connection.UserLowId;

        bool otherActive =
            await _authorization.IsActiveTravelerAsync(
                otherUserId, cancellationToken);

        bool blocked =
            await _authorization.HasBlockBetweenUsersAsync(
                actorId,
                otherUserId,
                cancellationToken);

        ChatAccessValidator.ValidateMessagingAccess(
            actorId,
            connection.UserLowId,
            connection.UserHighId,
            connection.Status == "Active",
            blocked,
            true,
            otherActive);

        var messages = new ConnectMeMessageRepository(_db);

        bool visible = await messages
            .VisibleMessages(actorId)
            .AnyAsync(message =>
                message.MessageId == stored.MessageId &&
                message.ConnectionId == stored.ConnectionId,
                cancellationToken);

        if (!visible)
        {
            throw new UnauthorizedAccessException(
                "Message replay access denied.");
        }

        if (stored.Sequence <= 0 ||
            stored.Sequence > connection.LastMessageSequence ||
            stored.RequestHash.Length != 32 ||
            stored.RowVersion.Length != 8)
        {
            throw new InvalidOperationException(
                "Stored message metadata is invalid.");
        }

        if (expectedConnectionId.HasValue &&
            stored.ConnectionId != expectedConnectionId.Value)
        {
            throw new InvalidOperationException(
                "This message identifier has already been used.");
        }

        // Check equivalence only after current access
        // authorization and visibility verification.
        if (!CryptographicOperations.FixedTimeEquals(
                stored.RequestHash, hash))
        {
            throw new InvalidOperationException(
                "This message identifier has already been used.");
        }

        if (stored.Kind is not
            ("Text" or "Location" or "Contact" or "Image" or "Pdf" or "TripShare"))
        {
            throw new ValidationException(
                "This message replay is not yet enabled.");
        }

        LocationPayloadDto? location = null;
        ContactPayloadDto? contact = null;
        TripSharePayloadDto? tripShare = null;

        switch (stored.Kind)
        {
            case "Text":
            case "Image":
            case "Pdf":
                if (stored.PayloadJson is not null)
                {
                    throw new InvalidOperationException(
                        "Stored message payload is invalid.");
                }
                break;

            case "Location":
                location = ReadPayload<LocationPayloadDto>(
                    stored.PayloadJson);
                break;

            case "Contact":
                contact = ReadPayload<ContactPayloadDto>(
                    stored.PayloadJson);
                break;

            case "TripShare":
                tripShare = ReadPayload<TripSharePayloadDto>(
                    stored.PayloadJson);
                break;
        }

        var assignedAttachments = await _db.Attachments
            .AsNoTracking()
            .Where(item =>
                item.ConnectionId == stored.ConnectionId &&
                item.MessageId == stored.MessageId)
            .ToListAsync(cancellationToken);

        bool attachmentKind =
            stored.Kind is "Image" or "Pdf";

        if ((!attachmentKind && assignedAttachments.Count != 0) ||
            (attachmentKind && assignedAttachments.Count == 0) ||
            assignedAttachments.Any(item =>
                item.UploaderId != actorId ||
                !MatchesMimeType(stored.Kind, item.MimeType)))
        {
            throw new InvalidOperationException(
                "Stored attachment metadata is invalid.");
        }

        var visibleAttachments = assignedAttachments
            .Where(item =>
                item.Status == "Ready" &&
                item.RevokedAt == null)
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.AttachmentId)
            .Select(MapAttachment)
            .ToList();

        // Fail closed when an attachment is no longer available.
        // Never recreate or expose revoked content.
        if (attachmentKind &&
            visibleAttachments.Count != assignedAttachments.Count)
        {
            throw new UnauthorizedAccessException(
                "Message replay access denied.");
        }

        // Validate the current persisted payload.
        // Do not recreate or disclose old edited content.
        MessagePayloadValidator.ValidateSendMessage(
            actorId,
            new SendMessageRequestDto
            {
                ConnectionId = stored.ConnectionId,
                ClientMessageId = stored.ClientMessageId,
                Kind = stored.Kind,
                Text = stored.Text,
                Location = location,
                Contact = contact,
                TripId = tripShare?.TripId,
                AttachmentIds = assignedAttachments
                    .Select(item => item.AttachmentId)
                    .ToList(),
                ReplyToMessageId = stored.ReplyToMessageId
            });

        Guid? replyId = null;

        if (stored.ReplyToMessageId.HasValue &&
            await messages.VisibleMessages(actorId)
                .AnyAsync(message =>
                    message.MessageId ==
                        stored.ReplyToMessageId.Value &&
                    message.ConnectionId ==
                        stored.ConnectionId,
                    cancellationToken))
        {
            replyId = stored.ReplyToMessageId;
        }

        var receipt = await _db.MessageReceipts
            .AsNoTracking()
            .SingleOrDefaultAsync(item =>
                item.MessageId == stored.MessageId &&
                item.RecipientId == otherUserId,
                cancellationToken);

        return new MessageResponseDto
        {
            MessageId = stored.MessageId,
            ConnectionId = stored.ConnectionId,
            SenderId = stored.SenderId,
            ClientMessageId = stored.ClientMessageId,
            Sequence = stored.Sequence,
            Kind = stored.Kind,
            Text = stored.Text,
            Location = location,
            Contact = contact,
            TripShare = tripShare,
            Attachments = visibleAttachments,
            ReplyToMessageId = replyId,
            SentAt = stored.SentAt.UtcDateTime,
            EditedAt = stored.EditedAt?.UtcDateTime,
            DeliveredAt = receipt?.DeliveredAt?.UtcDateTime,
            ReadAt = receipt?.ReadAt?.UtcDateTime,
            Version = stored.RowVersion.ToArray(),
            IsDeleted = false,
            IsForwarded = stored.IsForwarded
        };
    }

    /// <summary>
    /// Builds the read-only snapshot for a TripShare message from the
    /// sender's own trip. Another user's, deleted or unknown trip is
    /// refused with the same answer; only Saved, Active or Completed trips
    /// can be shared, and private notes are never copied.
    /// </summary>
    private async Task<TripSharePayloadDto> BuildTripSnapshotAsync(
        Guid actorId,
        Guid tripId,
        CancellationToken ct)
    {
        var trip = await _db.Trips
            .AsNoTracking()
            .FirstOrDefaultAsync(item =>
                item.TripId == tripId &&
                item.UserId == actorId &&
                !item.IsDeleted,
                ct);

        if (trip is null)
        {
            throw new UnauthorizedAccessException(
                "Trip is unavailable.");
        }

        if (trip.Status is not ("Saved" or "Active" or "InProgress" or "Completed"))
        {
            throw new ValidationException(
                "Only a saved trip can be shared.");
        }

        var districtName = await _db.Districts
            .AsNoTracking()
            .Where(item => item.DistrictId == trip.DistrictId)
            .Select(item => item.Name)
            .FirstOrDefaultAsync(ct);

        var days = await _db.ItineraryDays
            .AsNoTracking()
            .Where(item => item.TripId == tripId && item.IsActive)
            .OrderBy(item => item.DayNumber)
            .ToListAsync(ct);

        var stops = await (
            from stop in _db.TripStops.AsNoTracking()
            join attraction in _db.Attractions.IgnoreQueryFilters().AsNoTracking()
                on stop.AttractionId equals attraction.AttractionId
            where stop.TripId == tripId
            orderby stop.SortOrder
            select new
            {
                stop.DayId,
                stop.AttractionId,
                attraction.Name,
                stop.VisitMinutes,
                stop.PlannedArrivalUtc
            }).ToListAsync(ct);

        var dayDtos = days.Select(day => new TripShareDayDto
        {
            DayNumber = day.DayNumber,
            Date = day.LocalDate,
            Places = stops
                .Where(stop => stop.DayId == day.DayId)
                .Select(stop => new TripSharePlaceDto
                {
                    AttractionId = stop.AttractionId,
                    Name = stop.Name,
                    VisitMinutes = stop.VisitMinutes,
                    PlannedArrivalUtc = stop.PlannedArrivalUtc
                })
                .ToList()
        }).ToList();

        return new TripSharePayloadDto
        {
            TripId = trip.TripId,
            Title = trip.Title,
            DistrictName = districtName,
            StartDate = trip.StartDate,
            EndDate = trip.EndDate,
            PlaceCount = dayDtos.Sum(day => day.Places.Count),
            Days = dayDtos
        };
    }

    private static T ReadPayload<T>(string? json)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException(
                "Stored message payload is invalid.");
        }

        try
        {
            return JsonSerializer.Deserialize<T>(
                json, JsonOptions)
                ?? throw new InvalidOperationException(
                    "Stored message payload is invalid.");
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "Stored message payload is invalid.");
        }
    }

    private async Task<List<Attachment>> LockAttachmentsAsync(
        Guid actorId,
        SendMessageRequestDto request,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        var attachments = new List<Attachment>();

        // Stable lock order prevents conflicting
        // attachment acquisition order.
        foreach (Guid attachmentId in
            request.AttachmentIds.OrderBy(id => id))
        {
            var attachment = await _db.Attachments
                .FromSqlInterpolated(
                    $@"SELECT *
                       FROM [Attachments]
                           WITH (UPDLOCK, HOLDLOCK)
                       WHERE [AttachmentId] = {attachmentId}")
                .AsTracking()
                .SingleOrDefaultAsync(cancellationToken);

            // Uniform rejection avoids disclosing
            // another traveler's attachment state.
            if (attachment is null ||
                attachment.UploaderId != actorId ||
                attachment.ConnectionId != request.ConnectionId ||
                attachment.Status != "Ready" ||
                attachment.RevokedAt.HasValue ||
                attachment.MessageId.HasValue ||
                !MatchesMimeType(request.Kind, attachment.MimeType))
            {
                throw new ValidationException(
                    "Attachment is unavailable.");
            }

            attachments.Add(attachment);
        }

        return attachments;
    }

    private static bool MatchesMimeType(
        string kind,
        string mimeType)
    {
        if (string.IsNullOrWhiteSpace(mimeType))
        {
            return false;
        }

        return kind switch
        {
            "Image" => mimeType.StartsWith(
                "image/", StringComparison.OrdinalIgnoreCase)
                && mimeType.Length > 6,

            "Pdf" => string.Equals(
                mimeType,
                "application/pdf",
                StringComparison.OrdinalIgnoreCase),

            _ => false
        };
    }

    private static MessageAttachmentDto MapAttachment(
        Attachment attachment)
    {
        return new MessageAttachmentDto
        {
            AttachmentId = attachment.AttachmentId,
            OriginalName = attachment.OriginalName,
            MimeType = attachment.MimeType,
            SizeBytes = attachment.SizeBytes,
            Status = attachment.Status
        };
    }

    public async Task<MessageResponseDto> ForwardMessageAsync(
        Guid actorId,
        Guid sourceMessageId,
        ForwardMessageRequestDto request,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        MessageForwardingValidator.ValidateForwardRequest(
            actorId, sourceMessageId, request);

        byte[] hash = ConnectMeFingerprint.ToDatabaseBytes(
            ConnectMeFingerprint.ForForwardMessage(
                actorId, sourceMessageId, request));

        byte[] suppliedHash =
            ConnectMeFingerprint.ToDatabaseBytes(
                requestHash);

        if (!CryptographicOperations.FixedTimeEquals(
                hash, suppliedHash))
        {
            throw new ValidationException(
                "Request fingerprint mismatch.");
        }

        Guid targetId = request.TargetConnectionId!.Value;
        Guid clientId = request.ClientMessageId!.Value;

        cancellationToken.ThrowIfCancellationRequested();

        if (_db.Database.CurrentTransaction is not null ||
            System.Transactions.Transaction.Current is not null ||
            _db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException(
                "Independent transaction ownership is required.");
        }

        // Resolve only an immutable routing identifier.
        // No message content is returned or trusted here.
        // This query runs before serializable locks exist.
        var sourceConnectionId = await _db.Messages
            .AsNoTracking()
            .Where(message =>
                message.MessageId == sourceMessageId &&
                _db.Connections.Any(connection =>
                    connection.ConnectionId ==
                        message.ConnectionId &&
                    (connection.UserLowId == actorId ||
                     connection.UserHighId == actorId)))
            .Select(message => (Guid?)message.ConnectionId)
            .SingleOrDefaultAsync(cancellationToken);

        return await _transaction.ExecuteAsync(async ct =>
        {
            await AcquireClientMessageLockAsync(
                actorId, clientId, ct);

            if (!await _authorization.IsActiveTravelerAsync(
                    actorId, ct))
            {
                throw new UnauthorizedAccessException(
                    "An active traveler account is required.");
            }

            if (!sourceConnectionId.HasValue)
            {
                throw new UnauthorizedAccessException(
                    "Source message is unavailable.");
            }

            var messages = new ConnectMeMessageRepository(_db);

            // Acquire connection locks in a stable order.
            // Source history may remain available after
            // disconnection, but the target must be active.
            var connectionIds = new[]
            {
                sourceConnectionId.Value,
                targetId
            }
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

            foreach (Guid id in connectionIds)
            {
                var locked = await _db.Connections
                    .FromSqlInterpolated(
                        $@"SELECT *
                           FROM [Connections]
                               WITH (UPDLOCK, HOLDLOCK)
                           WHERE [ConnectionId] = {id}")
                    .AsTracking()
                    .Where(item =>
                        item.UserLowId == actorId ||
                        item.UserHighId == actorId)
                    .SingleOrDefaultAsync(ct);

                if (locked is null)
                {
                    throw new UnauthorizedAccessException(
                        "Conversation access denied.");
                }
            }

            var target = await LockConnectionAsync(
                actorId, targetId, ct);

            // Preliminary routing is not authorization.
            // Reverify membership, source sender integrity,
            // blocks, hidden/cleared/deleted state and
            // source visibility after acquiring locks.
            if (!await messages.VisibleMessages(actorId)
                .AnyAsync(item =>
                    item.MessageId == sourceMessageId &&
                    item.ConnectionId ==
                        sourceConnectionId.Value,
                    ct))
            {
                throw new UnauthorizedAccessException(
                    "Source message is unavailable.");
            }

            var policy = new MessageForwardingPolicy(
                messages, _authorization);

            await policy.ValidateForwardAccessAsync(
                actorId,
                sourceConnectionId.Value,
                sourceMessageId,
                targetId,
                ct);

            var committed = await ReadCommittedAsync(
                actorId,
                clientId,
                hash,
                targetId,
                ct);

            if (committed is not null)
            {
                return committed;
            }

            var original = await messages
                .VisibleMessages(actorId)
                .SingleOrDefaultAsync(item =>
                    item.MessageId == sourceMessageId &&
                    item.ConnectionId ==
                        sourceConnectionId.Value,
                    ct);

            if (original is null)
            {
                throw new UnauthorizedAccessException(
                    "Source message is unavailable.");
            }

            // Do not copy attachment ownership or
            // protected storage keys across conversations.
            if (original.Kind is not
                ("Text" or "Location" or "Contact"))
            {
                throw new ValidationException(
                    "Media forwarding is not yet enabled.");
            }

            if (await _db.Attachments.AnyAsync(item =>
                item.MessageId == original.MessageId &&
                item.ConnectionId == original.ConnectionId,
                ct))
            {
                throw new ValidationException(
                    "Source attachment forwarding is unavailable.");
            }

            LocationPayloadDto? location =
                original.Kind == "Location"
                    ? ReadPayload<LocationPayloadDto>(
                        original.PayloadJson)
                    : null;

            ContactPayloadDto? contact =
                original.Kind == "Contact"
                    ? ReadPayload<ContactPayloadDto>(
                        original.PayloadJson)
                    : null;

            if (original.Kind == "Text" &&
                original.PayloadJson is not null)
            {
                throw new InvalidOperationException(
                    "Stored message payload is invalid.");
            }

            MessagePayloadValidator.ValidateSendMessage(
                actorId,
                new SendMessageRequestDto
                {
                    ConnectionId = targetId,
                    ClientMessageId = clientId,
                    Kind = original.Kind,
                    Text = original.Text,
                    Location = location,
                    Contact = contact
                });

            if (target.LastMessageSequence < 0 ||
                target.LastChangeSequence < 0 ||
                target.LastMessageSequence == long.MaxValue ||
                target.LastChangeSequence == long.MaxValue)
            {
                throw new InvalidOperationException(
                    "Conversation sequence is unavailable.");
            }

            target.LastMessageSequence =
                checked(target.LastMessageSequence + 1);

            target.LastChangeSequence =
                checked(target.LastChangeSequence + 1);

            var now = DateTimeOffset.UtcNow;

            var forwarded = new Message
            {
                ConnectionId = targetId,
                SenderId = actorId,
                ClientMessageId = clientId,
                RequestHash = hash,
                Sequence = target.LastMessageSequence,
                Kind = original.Kind,
                Text = original.Text,
                PayloadJson = original.Kind switch
                {
                    "Location" => JsonSerializer.Serialize(
                        location, JsonOptions),

                    "Contact" => JsonSerializer.Serialize(
                        contact, JsonOptions),

                    _ => null
                },
                ReplyToMessageId = null,
                SentAt = now,
                IsForwarded = true
            };

            _db.Messages.Add(forwarded);
            if (_notificationProducerEnabled)
            {
                ConnectMeNotificationProducer.StageMessage(_db, target, forwarded);
            }

            await RestoreRecipientInboxAsync(
                actorId,
                target,
                forwarded,
                ct);

            _db.ChangeFeeds.Add(new ChangeFeed
            {
                ConnectionId = targetId,
                ChangeSequence = target.LastChangeSequence,
                EventType = "RefreshRequired",
                MessageId = forwarded.MessageId,
                AudienceUserId = null,
                PayloadJson = null,
                CreatedAt = now
            });

            await _db.SaveChangesAsync(ct);

            ConnectMeValidator.ValidateVersion(
                forwarded.RowVersion);

            return new MessageResponseDto
            {
                MessageId = forwarded.MessageId,
                ConnectionId = forwarded.ConnectionId,
                SenderId = actorId,
                ClientMessageId = clientId,
                Sequence = forwarded.Sequence,
                Kind = forwarded.Kind,
                Text = forwarded.Text,
                Location = location,
                Contact = contact,
                ReplyToMessageId = null,
                SentAt = forwarded.SentAt.UtcDateTime,
                Version = forwarded.RowVersion.ToArray(),
                IsForwarded = true,
                IsDeleted = false
            };

        }, cancellationToken);
    }

    /// <summary>
    /// Staged version-aware text editing.
    /// Final editing time-limit policy and runtime
    /// activation remain subject to lead approval.
    /// </summary>
    public async Task<MessageResponseDto> EditMessageAsync(
        Guid actorId,
        Guid messageId,
        EditMessageRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        var input = new EditMessageRequestDto
        {
            Content = request.Content,
            ExpectedVersion =
                request.ExpectedVersion?.ToArray()!
        };

        ConnectMeValidator.ValidateVersion(
            input.ExpectedVersion);

        ConnectMeValidator.ValidateMessageText(
            input.Content);

        try
        {
            _ = new System.Text.UTF8Encoding(false, true)
                .GetByteCount(input.Content);
        }
        catch (System.Text.EncoderFallbackException)
        {
            throw new ValidationException(
                "Invalid Unicode input.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Resolve an immutable connection identifier as a
        // routing hint only. Do not treat this preliminary
        // lookup as authorization.
        //
        // All security and mutation state are rechecked
        // inside the owned serializable transaction.

        if (_db.Database.CurrentTransaction is not null ||
            System.Transactions.Transaction.Current is not null ||
            _db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException(
                "Independent transaction ownership is required.");
        }

        Guid? connectionHint = await _db.Messages
            .AsNoTracking()
            .Where(message =>
                message.MessageId == messageId &&
                message.SenderId == actorId)
            .Select(message => (Guid?)message.ConnectionId)
            .SingleOrDefaultAsync(cancellationToken);

        return await _transaction.ExecuteAsync(async ct =>
        {
            if (!await _authorization.IsActiveTravelerAsync(
                    actorId, ct) ||
                !connectionHint.HasValue)
            {
                throw new UnauthorizedAccessException(
                    "Message editing access denied.");
            }

            // Acquire the conversation lock before
            // loading or modifying the message row.
            var connection = await LockConnectionAsync(
                actorId,
                connectionHint.Value,
                ct);

            var messages =
                new ConnectMeMessageRepository(_db);

            var policy = new MessageMutationPolicy(
                messages, _authorization);

            await policy.ValidateEditAccessAsync(
                actorId,
                connection.ConnectionId,
                messageId,
                ct);

            var message = await _db.Messages
                .FromSqlInterpolated(
                    $@"SELECT *
                       FROM [Messages]
                           WITH (UPDLOCK, HOLDLOCK)
                       WHERE [MessageId] = {messageId}")
                .AsTracking()
                .SingleOrDefaultAsync(item =>
                    item.ConnectionId ==
                        connection.ConnectionId &&
                    item.SenderId == actorId,
                    ct);

            if (message is null)
            {
                throw new UnauthorizedAccessException(
                    "Message editing access denied.");
            }

            MessageMutationValidator.ValidateEditMessage(
                actorId,
                message.MessageId,
                message.SenderId,
                message.Kind,
                message.DeletedForEveryoneAt.HasValue,
                false,
                input);

            if (message.Sequence <= 0 ||
                message.Sequence >
                    connection.LastMessageSequence ||
                message.RequestHash.Length != 32 ||
                message.RowVersion.Length != 8 ||
                message.PayloadJson is not null ||
                await _db.Attachments.AnyAsync(item =>
                    item.ConnectionId ==
                        connection.ConnectionId &&
                    item.MessageId == message.MessageId,
                    ct))
            {
                throw new InvalidOperationException(
                    "Stored message metadata is invalid.");
            }

            if (!message.RowVersion.AsSpan()
                .SequenceEqual(input.ExpectedVersion))
            {
                throw new DbUpdateConcurrencyException(
                    "Message version has changed.");
            }

            _db.Entry(message)
                .Property(item => item.RowVersion)
                .OriginalValue =
                    input.ExpectedVersion.ToArray();

            if (connection.LastChangeSequence < 0 ||
                connection.LastChangeSequence == long.MaxValue)
            {
                throw new InvalidOperationException(
                    "Conversation change sequence is unavailable.");
            }

            var now = DateTimeOffset.UtcNow;

            var minimum =
                message.EditedAt ?? message.SentAt;

            if (now < minimum)
            {
                now = minimum;
            }

            message.Text = input.Content;
            message.EditedAt = now;

            // Editing must not allocate a new message
            // sequence or replace the original send hash.
            connection.LastChangeSequence =
                checked(connection.LastChangeSequence + 1);

            _db.ChangeFeeds.Add(new ChangeFeed
            {
                ConnectionId = connection.ConnectionId,
                ChangeSequence =
                    connection.LastChangeSequence,
                EventType = "RefreshRequired",
                MessageId = message.MessageId,
                AudienceUserId = null,
                PayloadJson = null,
                CreatedAt = now
            });

            await _db.SaveChangesAsync(ct);

            ConnectMeValidator.ValidateVersion(
                message.RowVersion);

            // Reuse the existing authorized current-state
            // projection without reconstructing old content.
            var result = await ReadCommittedAsync(
                actorId,
                message.ClientMessageId,
                message.RequestHash.ToArray(),
                connection.ConnectionId,
                ct);

            return result ??
                throw new InvalidOperationException(
                    "Edited message projection is unavailable.");

        }, cancellationToken);
    }

    private async Task AcquireClientMessageLockAsync(
        Guid actorId,
        Guid clientMessageId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            clientMessageId, nameof(clientMessageId));

        string resource =
            "SoloMate.ConnectMe.ClientMessage.v1:" +
            actorId.ToString("D") + ":" +
            clientMessageId.ToString("D");

        // SQL Server owns the lock until transaction
        // commit or rollback. No independent commit,
        // process-local lock or automatic retry.
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $@"
                DECLARE @LockResult int;

                EXEC @LockResult = sys.sp_getapplock
                    @Resource = {resource},
                    @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction',
                    @LockTimeout = 15000,
                    @DbPrincipal = 'public';

                IF @LockResult < 0
                BEGIN
                    THROW 51001,
                        'Client message lock acquisition failed.',
                        1;
                END;",
            cancellationToken);
    }

    /// <summary>
    /// Restore a recipient's existing hidden conversation
    /// only for an authorized newly created message.
    ///
    /// The caller must already hold the authorized
    /// conversation lock inside the owned serializable
    /// transaction.
    ///
    /// This helper never creates preferences, commits
    /// independently or restores cleared history.
    /// </summary>
    private async Task RestoreRecipientInboxAsync(
        Guid actorId,
        Connection connection,
        Message newMessage,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        if (_db.Entry(connection).State ==
                EntityState.Detached ||
            _db.Entry(newMessage).State !=
                EntityState.Added)
        {
            throw new InvalidOperationException(
                "New message transaction state is required.");
        }

        if (connection.Status != "Active" ||
            newMessage.ConnectionId !=
                connection.ConnectionId ||
            newMessage.SenderId != actorId ||
            newMessage.Sequence <= 0 ||
            newMessage.Sequence !=
                connection.LastMessageSequence ||
            newMessage.DeletedForEveryoneAt.HasValue)
        {
            throw new InvalidOperationException(
                "New message restoration metadata is invalid.");
        }

        if (connection.UserLowId == connection.UserHighId ||
            (connection.UserLowId != actorId &&
             connection.UserHighId != actorId))
        {
            throw new UnauthorizedAccessException(
                "Conversation restoration access denied.");
        }

        Guid recipientId =
            connection.UserLowId == actorId
                ? connection.UserHighId
                : connection.UserLowId;

        // Revalidate both participants and blocking
        // authorization inside the same transaction.
        bool actorActive =
            await _authorization.IsActiveTravelerAsync(
                actorId, cancellationToken);

        bool recipientActive =
            await _authorization.IsActiveTravelerAsync(
                recipientId, cancellationToken);

        bool blocked =
            await _authorization.HasBlockBetweenUsersAsync(
                actorId,
                recipientId,
                cancellationToken);

        ChatAccessValidator.ValidateMessagingAccess(
            actorId,
            connection.UserLowId,
            connection.UserHighId,
            connection.Status == "Active",
            blocked,
            actorActive,
            recipientActive);

        // Only an existing recipient preference is eligible.
        // No preference creation occurs during message sending.
        // Lock order remains conversation -> preference.
        var preference = await _db.ConversationPreferences
            .FromSqlInterpolated(
                $@"SELECT *
                   FROM [ConversationPreferences]
                       WITH (UPDLOCK, HOLDLOCK)
                   WHERE [ConnectionId] = {connection.ConnectionId}
                     AND [UserId] = {recipientId}")
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);

        if (preference is null)
            return;

        if (preference.RowVersion.Length != 8 ||
            preference.LastClearedSequence < 0 ||
            preference.LastClearedSequence >
                connection.LastMessageSequence)
        {
            throw new InvalidOperationException(
                "Stored conversation preference is invalid.");
        }

        if (!preference.HiddenFromInbox ||
            newMessage.Sequence <=
                preference.LastClearedSequence)
        {
            // Ordinary messages must not unnecessarily
            // modify preference rowversions.
            return;
        }

        // EF Core retains the loaded SQL rowversion
        // as the original concurrency token.
        //
        // Change only inbox visibility and update time.
        // Preserve cutoff, pin, mute, archive and unread flags.
        preference.HiddenFromInbox = false;

        var now = DateTimeOffset.UtcNow;

        preference.UpdatedAt =
            now < preference.UpdatedAt
                ? preference.UpdatedAt
                : now;

        // Do not save or commit here.
        //
        // The existing new-message SaveChangesAsync call
        // persists this update, the new message, attachment
        // assignments, counters and change-feed metadata
        // together.
        //
        // The existing shared new-message refresh marker
        // also informs the recipient to refresh the inbox.
    }

    public Task<MessageResponseDto> SendMessageAsync(
        Guid actorId,
        SendMessageRequestDto request,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        MessagePayloadValidator.ValidateSendMessage(
            actorId, request);

        // Snapshot mutable attachment identifiers.
        // Never persist data that differs from the
        // validated canonical fingerprint.
        var input = new SendMessageRequestDto
        {
            ConnectionId = request.ConnectionId,
            ClientMessageId = request.ClientMessageId,
            Kind = request.Kind,
            Text = request.Text,
            AttachmentIds = request.AttachmentIds.ToList(),
            ReplyToMessageId = request.ReplyToMessageId,
            Location = request.Location,
            Contact = request.Contact,
            TripId = request.TripId
        };

        string canonicalHash =
            ConnectMeFingerprint.ForSendMessage(
                actorId, input);

        byte[] hash =
            ConnectMeFingerprint.ToDatabaseBytes(
                canonicalHash);

        byte[] suppliedHash =
            ConnectMeFingerprint.ToDatabaseBytes(
                requestHash);

        if (!CryptographicOperations.FixedTimeEquals(
                hash, suppliedHash))
        {
            throw new ValidationException(
                "Request fingerprint mismatch.");
        }

        return _transaction.ExecuteAsync(async ct =>
        {
            await AcquireClientMessageLockAsync(
                actorId,
                input.ClientMessageId!.Value,
                ct);

            var connection = await LockConnectionAsync(
                actorId,
                input.ConnectionId!.Value,
                ct);

            var committed = await ReadCommittedAsync(
                actorId,
                input.ClientMessageId!.Value,
                hash,
                connection.ConnectionId,
                ct);

            if (committed is not null)
            {
                // Return without reexecuting the mutation.
                // No new sequence or change-feed allocation.
                return committed;
            }

            await _accessPolicy.ValidateSendAccessAsync(
                actorId, input, ct);

            var attachments = await LockAttachmentsAsync(
                actorId, input, ct);

            if (connection.LastMessageSequence < 0 ||
                connection.LastChangeSequence < 0 ||
                connection.LastMessageSequence == long.MaxValue ||
                connection.LastChangeSequence == long.MaxValue)
            {
                throw new InvalidOperationException(
                    "Conversation sequence is unavailable.");
            }

            long messageSequence =
                checked(connection.LastMessageSequence + 1);

            long changeSequence =
                checked(connection.LastChangeSequence + 1);

            TripSharePayloadDto? tripSnapshot =
                input.Kind == "TripShare"
                    ? await BuildTripSnapshotAsync(
                        actorId, input.TripId!.Value, ct)
                    : null;

            string? payload = input.Kind switch
            {
                "TripShare" => JsonSerializer.Serialize(
                    tripSnapshot, JsonOptions),

                "Location" => JsonSerializer.Serialize(
                    input.Location, JsonOptions),

                "Contact" => JsonSerializer.Serialize(
                    input.Contact, JsonOptions),

                "Text" or "Image" or "Pdf" => null,

                _ => throw new ValidationException(
                    "Unsupported message kind.")
            };

            var now = DateTimeOffset.UtcNow;

            var message = new Message
            {
                ConnectionId = connection.ConnectionId,
                SenderId = actorId,
                ClientMessageId =
                    input.ClientMessageId!.Value,
                RequestHash = hash,
                Sequence = messageSequence,
                Kind = input.Kind,
                Text = input.Text,
                PayloadJson = payload,
                SentAt = now,
                ReplyToMessageId = input.ReplyToMessageId,
                IsForwarded = false
            };

            connection.LastMessageSequence =
                messageSequence;

            connection.LastChangeSequence =
                changeSequence;

            _db.Messages.Add(message);
            if (_notificationProducerEnabled)
            {
                ConnectMeNotificationProducer.StageMessage(_db, connection, message);
            }

            foreach (var attachment in attachments)
            {
                attachment.MessageId = message.MessageId;
            }

            await RestoreRecipientInboxAsync(
                actorId,
                connection,
                message,
                ct);

            // Internal metadata-only refresh marker.
            // Notification staging is conditional on explicit producer activation.
            // No external SignalR or push delivery occurs here.
            _db.ChangeFeeds.Add(new ChangeFeed
            {
                ConnectionId = connection.ConnectionId,
                AudienceUserId = null,
                ChangeSequence = changeSequence,
                EventType = "RefreshRequired",
                MessageId = message.MessageId,
                PayloadJson = null,
                CreatedAt = now
            });

            // The executor retains transaction ownership.
            // Flush only to obtain the SQL rowversion.
            await _db.SaveChangesAsync(ct);

            ConnectMeValidator.ValidateVersion(
                message.RowVersion);

            return new MessageResponseDto
            {
                MessageId = message.MessageId,
                ConnectionId = message.ConnectionId,
                SenderId = message.SenderId,
                ClientMessageId = message.ClientMessageId,
                Sequence = message.Sequence,
                Kind = message.Kind,
                Text = message.Text,
                Location = input.Location,
                Contact = input.Contact,
                TripShare = tripSnapshot,
                ReplyToMessageId = input.ReplyToMessageId,
                Attachments = attachments
                    .OrderBy(item => item.CreatedAt)
                    .ThenBy(item => item.AttachmentId)
                    .Select(MapAttachment)
                    .ToList(),
                SentAt = message.SentAt.UtcDateTime,
                Version = message.RowVersion.ToArray(),
                IsDeleted = false,
                IsForwarded = false
            };
        }, cancellationToken);
    }
}
