using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Services.ConnectMe.Security;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe.Transactions;

/// <summary>
/// Actor-specific message visibility mutations.
/// Preserves original messages, attachments and receipts.
/// Runtime registration remains deferred.
/// </summary>
public sealed class ConnectMePersonalMutationRepository : IConnectMePersonalMutationRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeTransactionExecutor _transaction;
    private readonly ConnectMeTransactionalReplayGuard _replay;

    private readonly ConnectMeHistoricalVisibilityRepository _historical;


    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public ConnectMePersonalMutationRepository(
        AppDbContext db)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));

        _transaction =
            new ConnectMeTransactionExecutor(db);

        _replay =
            new ConnectMeTransactionalReplayGuard(db);



        _historical = new ConnectMeHistoricalVisibilityRepository(db);


    }

    private async Task AcquireOperationLockAsync(
        Guid actorId,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        string resource =
            "SoloMate.ConnectMe.MutationOperation.v1:" +
            actorId.ToString("D") + ":" +
            operationId.ToString("D");

        // The operation lock belongs to the SQL transaction.
        // It is automatically released at commit or rollback.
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
                    THROW 51002,
                        'Mutation operation lock acquisition failed.',
                        1;
                END;",
            cancellationToken);
    }

    private async Task<Connection> LockConversationAsync(
        Guid actorId,
        Guid connectionId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        var connection = await _db.Connections
            .FromSqlInterpolated(
                $@"SELECT *
                   FROM [Connections]
                       WITH (UPDLOCK, HOLDLOCK)
                   WHERE [ConnectionId] = {connectionId}")
            .AsTracking()
            .SingleOrDefaultAsync(item =>
                item.UserLowId == actorId ||
                item.UserHighId == actorId,
                cancellationToken);

        if (connection is null)
        {
            throw new UnauthorizedAccessException(
                "Conversation access denied.");
        }

        // Acquire the membership-filtered conversation
        // update lock before the historical eligibility
        // read. This avoids a shared-to-update lock
        // conversion between concurrent personal writers.
        // Authorization remains inside the same owned
        // serializable transaction.
        if (!await _historical.CanReadHistoryAsync(
                actorId,
                connectionId,
                cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Conversation access denied.");
        }

        // Preserve the existing historical-access contract.
        // Personal deletion is not a new outbound message.
        if (connection.Status is not
            ("Active" or "Disconnected"))
        {
            throw new ValidationException(
                "Conversation state is unavailable.");
        }

        // Blocking does not revoke actor-owned personal mutations.

        return connection;
    }

    /// <summary>
    /// Apply a version-aware partial update to
    /// the authenticated actor's conversation preferences.
    ///
    /// All writers serialize using the established
    /// conversation -> preference lock ordering.
    /// </summary>
    public Task<ChatPreferencesResponseDto>
        UpdatePreferencesAsync(
            Guid actorId,
            Guid connectionId,
            VersionedChatPreferencesRequestDto request,
            CancellationToken cancellationToken = default)
    {
        byte[]? expectedVersion =
            VersionedChatPreferencesValidator.ValidateUpdate(
                actorId,
                connectionId,
                request);

        // Snapshot all caller-controlled values.
        bool? isPinned = request.IsPinned;
        bool? isMuted = request.IsMuted;
        bool? isArchived = request.IsArchived;
        bool? markedUnread = request.MarkedUnread;

        return _transaction.ExecuteAsync(async ct =>
        {
            // The same conversation lock is used by
            // Clear Chat, Delete Chat and message creation.
            var connection =
                await LockConversationAsync(
                    actorId,
                    connectionId,
                    ct);

            if (connection.LastMessageSequence < 0 ||
                connection.LastChangeSequence < 0)
            {
                throw new InvalidOperationException(
                    "Conversation sequence is unavailable.");
            }

            var preference =
                await _db.ConversationPreferences
                    .FromSqlInterpolated(
                        $@"SELECT *
                           FROM [ConversationPreferences]
                               WITH (UPDLOCK, HOLDLOCK)
                           WHERE [ConnectionId] = {connectionId}
                             AND [UserId] = {actorId}")
                    .AsTracking()
                    .SingleOrDefaultAsync(ct);

            // Initialization and update requests are
            // intentionally distinct. Never silently
            // convert a stale request into an update.
            PreferenceVersionValidator.ValidateCurrentVersion(
                preference is not null,
                preference?.RowVersion,
                expectedVersion);

            var now = DateTimeOffset.UtcNow;

            bool created = preference is null;

            if (preference is null)
            {
                preference = new ConversationPreference
                {
                    ConnectionId = connectionId,
                    UserId = actorId,
                    UpdatedAt = now
                };

                _db.ConversationPreferences.Add(
                    preference);
            }
            else
            {
                if (preference.LastClearedSequence < 0 ||
                    preference.LastClearedSequence >
                        connection.LastMessageSequence ||
                    preference.IsPinned !=
                        preference.PinnedAt.HasValue ||
                    preference.UpdatedAt.Offset !=
                        TimeSpan.Zero ||
                    (preference.PinnedAt.HasValue &&
                     preference.PinnedAt.Value.Offset !=
                        TimeSpan.Zero))
                {
                    throw new InvalidOperationException(
                        "Stored conversation preference is invalid.");
                }

                // Retain the exact supplied concurrency
                // token as the EF original value.
                _db.Entry(preference)
                    .Property(item => item.RowVersion)
                    .OriginalValue =
                        expectedVersion!.ToArray();

                if (now < preference.UpdatedAt)
                {
                    now = preference.UpdatedAt;
                }
            }

            long originalCutoff =
                preference.LastClearedSequence;

            bool originalHidden =
                preference.HiddenFromInbox;

            bool changed = created;

            if (isPinned.HasValue &&
                preference.IsPinned != isPinned.Value)
            {
                preference.IsPinned =
                    isPinned.Value;

                preference.PinnedAt =
                    isPinned.Value
                        ? now
                        : null;

                changed = true;
            }

            if (isMuted.HasValue &&
                preference.IsMuted != isMuted.Value)
            {
                preference.IsMuted =
                    isMuted.Value;

                changed = true;
            }

            if (isArchived.HasValue &&
                preference.IsArchived != isArchived.Value)
            {
                preference.IsArchived =
                    isArchived.Value;

                changed = true;
            }

            if (markedUnread.HasValue &&
                preference.MarkedUnread != markedUnread.Value)
            {
                preference.MarkedUnread =
                    markedUnread.Value;

                changed = true;
            }

            // Direct preference updates must never
            // restore cleared history or a deleted inbox.
            if (preference.LastClearedSequence !=
                    originalCutoff ||
                preference.HiddenFromInbox !=
                    originalHidden)
            {
                throw new InvalidOperationException(
                    "Unrelated preference state was modified.");
            }

            if (changed)
            {
                if (connection.LastChangeSequence ==
                    long.MaxValue)
                {
                    throw new InvalidOperationException(
                        "Conversation change sequence is unavailable.");
                }

                preference.UpdatedAt = now;

                connection.LastChangeSequence =
                    checked(
                        connection.LastChangeSequence + 1);

                // Private metadata-only refresh event.
                // No message data or preference details
                // are disclosed to the other participant.
                _db.ChangeFeeds.Add(new ChangeFeed
                {
                    ConnectionId = connectionId,
                    AudienceUserId = actorId,
                    ChangeSequence =
                        connection.LastChangeSequence,
                    EventType = "RefreshRequired",
                    MessageId = null,
                    PayloadJson = null,
                    CreatedAt = now
                });

                // Obtain the database-generated rowversion.
                // The executor retains commit ownership.
                await _db.SaveChangesAsync(ct);
            }

            // A version-matched no-op preserves the
            // current rowversion, pin timestamp and feed.
            ConnectMeValidator.ValidateVersion(
                preference.RowVersion);

            return new ChatPreferencesResponseDto
            {
                ConnectionId = connectionId,
                IsPinned = preference.IsPinned,
                IsMuted = preference.IsMuted,
                IsArchived = preference.IsArchived,
                MarkedUnread = preference.MarkedUnread,
                Version = preference.RowVersion.ToArray()
            };

        }, cancellationToken);
    }

    public Task<MutationResultDto> ClearChatAsync(
        Guid actorId,
        Guid connectionId,
        ChatMutationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        return ApplyChatMutationAsync(
            actorId,
            connectionId,
            request,
            false,
            cancellationToken);
    }

    public Task<MutationResultDto> DeleteChatAsync(
        Guid actorId,
        Guid connectionId,
        ChatMutationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        return ApplyChatMutationAsync(
            actorId,
            connectionId,
            request,
            true,
            cancellationToken);
    }

    private Task<MutationResultDto> ApplyChatMutationAsync(
        Guid actorId,
        Guid connectionId,
        ChatMutationRequestDto request,
        bool hideFromInbox,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        MessageMutationValidator.ValidateChatMutation(
            actorId,
            connectionId,
            new MutationOperationRequestDto
            {
                OperationId = request.OperationId
            });

        Guid operationId = request.OperationId
            ?? throw new ValidationException(
                "Operation identifier is required.");

        byte[]? expectedVersion =
            PreferenceVersionValidator.ParseExpectedVersion(
                request.ExpectedVersion);

        string operationType =
            hideFromInbox
                ? "DeleteChat"
                : "ClearChat";

        // Generate the fingerprint exclusively from
        // server-validated operation inputs.
        string serverHash =
            hideFromInbox
                ? ConnectMeFingerprint.ForDeleteChat(
                    actorId,
                    connectionId,
                    operationId,
                    expectedVersion)
                : ConnectMeFingerprint.ForClearChat(
                    actorId,
                    connectionId,
                    operationId,
                    expectedVersion);

        byte[] hash =
            ConnectMeFingerprint.ToDatabaseBytes(
                serverHash);

        return _transaction.ExecuteAsync(async ct =>
        {
            // Maintain established lock acquisition order:
            // actor operation key, then conversation row.
            await AcquireOperationLockAsync(
                actorId,
                operationId,
                ct);

            var connection =
                await LockConversationAsync(
                    actorId,
                    connectionId,
                    ct);

            // Revalidate authorization and inspect a
            // committed result before version validation.
            //
            // Exact replay never reads a newer cutoff
            // or modifies the current preference row.
            var committed =
                await _replay.GetCommittedResultAsync(
                    actorId,
                    operationId,
                    serverHash,
                    ct);

            if (committed is not null)
            {
                if (committed.OperationId != operationId ||
                    committed.OperationType != operationType ||
                    committed.ConnectionId != connectionId ||
                    committed.MessageId.HasValue ||
                    committed.MessageVersion is not null ||
                    !committed.CutoffSequence.HasValue ||
                    committed.CutoffSequence.Value < 0 ||
                    committed.CutoffSequence.Value >
                        connection.LastMessageSequence ||
                    committed.PreferenceVersion is null ||
                    committed.PreferenceVersion.Length != 8)
                {
                    throw new InvalidOperationException(
                        "Committed chat mutation metadata is inconsistent.");
                }

                return committed;
            }

            if (connection.LastMessageSequence < 0 ||
                connection.LastChangeSequence < 0 ||
                connection.LastChangeSequence == long.MaxValue)
            {
                throw new InvalidOperationException(
                    "Conversation sequence is unavailable.");
            }

            // All preference writers must acquire the
            // same conversation lock before this row.
            var preference = await _db.ConversationPreferences
                .FromSqlInterpolated(
                    $@"SELECT *
                       FROM [ConversationPreferences]
                           WITH (UPDLOCK, HOLDLOCK)
                       WHERE [ConnectionId] = {connectionId}
                         AND [UserId] = {actorId}")
                .AsTracking()
                .SingleOrDefaultAsync(ct);

            PreferenceVersionValidator.ValidateCurrentVersion(
                preference is not null,
                preference?.RowVersion,
                expectedVersion);

            var now = DateTimeOffset.UtcNow;

            if (preference is null)
            {
                // Preserve centralized entity and
                // database defaults. Set trusted keys only.
                preference = new ConversationPreference
                {
                    ConnectionId = connectionId,
                    UserId = actorId,
                    UpdatedAt = now
                };

                _db.ConversationPreferences.Add(
                    preference);
            }
            else
            {
                if (preference.LastClearedSequence < 0 ||
                    preference.LastClearedSequence >
                        connection.LastMessageSequence)
                {
                    throw new InvalidOperationException(
                        "Stored clearance boundary is invalid.");
                }

                // Never replace the expected client
                // version with the current database version.
                _db.Entry(preference)
                    .Property(item => item.RowVersion)
                    .OriginalValue =
                        expectedVersion!.ToArray();

                if (now < preference.UpdatedAt)
                    now = preference.UpdatedAt;
            }

            long cutoff = Math.Max(
                preference.LastClearedSequence,
                connection.LastMessageSequence);

            preference.LastClearedSequence = cutoff;

            if (hideFromInbox)
                preference.HiddenFromInbox = true;

            // Clear Chat preserves HiddenFromInbox.
            // Both operations preserve all unrelated flags.
            preference.UpdatedAt = now;

            connection.LastChangeSequence =
                checked(connection.LastChangeSequence + 1);

            _db.ChangeFeeds.Add(new ChangeFeed
            {
                ConnectionId = connectionId,
                AudienceUserId = actorId,
                ChangeSequence =
                    connection.LastChangeSequence,
                EventType = "RefreshRequired",
                MessageId = null,
                PayloadJson = null,
                CreatedAt = now
            });

            // The first flush obtains the SQL-generated
            // preference rowversion. This is NOT a commit.
            await _db.SaveChangesAsync(ct);

            ConnectMeValidator.ValidateVersion(
                preference.RowVersion);

            var result = new MutationResultDto
            {
                OperationId = operationId,
                ConnectionId = connectionId,
                MessageId = null,
                OperationType = operationType,
                CutoffSequence = cutoff,
                CompletedAt = now.UtcDateTime,
                MessageVersion = null,
                PreferenceVersion =
                    preference.RowVersion.ToArray()
            };

            _db.MutationOperations.Add(
                new MutationOperation
                {
                    UserId = actorId,
                    OperationId = operationId,
                    OperationType = operationType,
                    ConnectionId = connectionId,
                    TargetMessageId = null,
                    RequestHash = hash,
                    FixedCutoffSequence = cutoff,
                    ResultJson =
                        JsonSerializer.Serialize(
                            result, JsonOptions),
                    CreatedAt = now
                });

            // Persist the exact committed result and
            // generated version in the same transaction.
            await _db.SaveChangesAsync(ct);

            return result;

        }, cancellationToken);
    }

    public async Task<MutationResultDto> DeleteForMeAsync(
        Guid actorId,
        Guid messageId,
        Guid operationId,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        MessageMutationValidator.ValidateDeleteForMe(
            actorId,
            messageId,
            new MutationOperationRequestDto
            {
                OperationId = operationId
            });

        string serverHash =
            ConnectMeFingerprint.ForDeleteForMe(
                actorId,
                messageId,
                operationId);

        byte[] hash =
            ConnectMeFingerprint.ToDatabaseBytes(
                serverHash);

        byte[] suppliedHash =
            ConnectMeFingerprint.ToDatabaseBytes(
                requestHash);

        if (!CryptographicOperations.FixedTimeEquals(
                hash, suppliedHash))
        {
            throw new ValidationException(
                "Request fingerprint mismatch.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (_db.Database.CurrentTransaction is not null ||
            System.Transactions.Transaction.Current is not null ||
            _db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException(
                "Independent transaction ownership is required.");
        }

        // Immutable connection routing hint only.
        // Current authorization must be checked again
        // within the owned serializable transaction.
        Guid? connectionHint = await _db.Messages
            .AsNoTracking()
            .Where(message =>
                message.MessageId == messageId &&
                _db.Connections.Any(connection =>
                    connection.ConnectionId ==
                        message.ConnectionId &&
                    (connection.UserLowId == actorId ||
                     connection.UserHighId == actorId)))
            .Select(message =>
                (Guid?)message.ConnectionId)
            .SingleOrDefaultAsync(cancellationToken);

        return await _transaction.ExecuteAsync(async ct =>
        {
            await AcquireOperationLockAsync(
                actorId, operationId, ct);

            if (!connectionHint.HasValue)
            {
                throw new UnauthorizedAccessException(
                    "Message access denied.");
            }

            // Acquire the conversation lock before
            // reading mutable visibility or operation state.
            var connection =
                await LockConversationAsync(
                    actorId,
                    connectionHint.Value,
                    ct);

            // Replay must precede personal visibility checks.
            // A successfully hidden message must not make
            // an otherwise authorized exact retry fail.
            var committed =
                await _replay.GetCommittedResultAsync(
                    actorId,
                    operationId,
                    serverHash,
                    ct);

            if (committed is not null)
            {
                if (committed.OperationType != "DeleteForMe" ||
                    committed.OperationId != operationId ||
                    committed.ConnectionId !=
                        connection.ConnectionId ||
                    committed.MessageId != messageId ||
                    committed.CutoffSequence.HasValue ||
                    committed.PreferenceVersion is not null ||
                    committed.MessageVersion is null ||
                    committed.MessageVersion.Length != 8)
                {
                    throw new InvalidOperationException(
                        "Committed operation metadata is inconsistent.");
                }

                return committed;
            }

            if (!await _historical.CanReadHistoricalMessageAsync(
                    actorId,
                    messageId,
                    ct))
            {
                throw new ValidationException(
                    "The message is unavailable.");
            }

            var message = await _historical
                .VisibleHistoricalContent(actorId)
                .AsNoTracking()
                .SingleOrDefaultAsync(item =>
                    item.MessageId == messageId &&
                    item.ConnectionId ==
                        connection.ConnectionId,
                    ct);

            if (message is null)
            {
                throw new ValidationException(
                    "The message is unavailable.");
            }

            if ((message.SenderId != connection.UserLowId &&
                 message.SenderId != connection.UserHighId) ||
                message.Sequence <= 0 ||
                message.Sequence >
                    connection.LastMessageSequence ||
                message.RowVersion.Length != 8)
            {
                throw new InvalidOperationException(
                    "Stored message metadata is invalid.");
            }

            // A new operation must target a currently
            // visible message. Equivalent committed replay
            // is handled above using the original key.
            bool alreadyHidden =
                await _db.MessageVisibilities
                    .AsNoTracking()
                    .AnyAsync(item =>
                        item.MessageId == messageId &&
                        item.UserId == actorId,
                        ct);

            if (alreadyHidden)
            {
                throw new ValidationException(
                    "The message is unavailable.");
            }

            if (connection.LastChangeSequence < 0 ||
                connection.LastChangeSequence == long.MaxValue)
            {
                throw new InvalidOperationException(
                    "Conversation change sequence is unavailable.");
            }

            var now = DateTimeOffset.UtcNow;

            if (now < message.SentAt)
            {
                now = message.SentAt;
            }

            now = now.ToUniversalTime();

            _db.MessageVisibilities.Add(
                new MessageVisibility
                {
                    MessageId = messageId,
                    UserId = actorId,
                    HiddenAt = now
                });

            connection.LastChangeSequence =
                checked(connection.LastChangeSequence + 1);

            // Personal event. No other participant receives
            // this event through the authorized change feed.
            _db.ChangeFeeds.Add(new ChangeFeed
            {
                ConnectionId = connection.ConnectionId,
                ChangeSequence =
                    connection.LastChangeSequence,
                EventType = "RefreshRequired",
                AudienceUserId = actorId,
                MessageId = null,
                PayloadJson = null,
                CreatedAt = now
            });

            var result = new MutationResultDto
            {
                OperationId = operationId,
                ConnectionId = connection.ConnectionId,
                MessageId = messageId,
                OperationType = "DeleteForMe",
                CompletedAt = now.UtcDateTime,
                MessageVersion =
                    message.RowVersion.ToArray(),
                PreferenceVersion = null,
                CutoffSequence = null
            };

            _db.MutationOperations.Add(
                new MutationOperation
                {
                    UserId = actorId,
                    OperationId = operationId,
                    OperationType = "DeleteForMe",
                    ConnectionId =
                        connection.ConnectionId,
                    TargetMessageId = messageId,
                    RequestHash = hash,
                    FixedCutoffSequence = null,
                    ResultJson =
                        JsonSerializer.Serialize(
                            result, JsonOptions),
                    CreatedAt = now
                });

            // One atomic save inside the executor-owned
            // transaction. No independent commit.
            await _db.SaveChangesAsync(ct);

            return result;

        }, cancellationToken);
    }
}
