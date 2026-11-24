using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Security;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Read-only persistence support for actor-scoped
/// committed mutation results.
///
/// Does not execute or repeat a mutation.
///
/// Transactional mutation implementations must repeat
/// authorization and replay checks within their own
/// transaction boundaries.
///
/// Runtime registration is intentionally deferred.
/// </summary>
public sealed class ConnectMeMutationOperationRepository :
    IMutationOperationRepository
{
    private readonly AppDbContext _db;

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public ConnectMeMutationOperationRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    private async Task<MutationOperation?> FindAuthorizedAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        ConnectMeValidator.ValidateId(
            userId, nameof(userId));

        ConnectMeValidator.ValidateOperationId(
            operationId);

        bool active = await _db.Users
            .AsNoTracking()
            .AnyAsync(user =>
                user.UserId == userId &&
                user.IsActive &&
                user.Role == UserRole.Traveler &&
                !_db.AccountRestrictions.Any(restriction =>
                    restriction.UserId == user.UserId &&
                    restriction.EndedAt == null),
                cancellationToken);

        if (!active)
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        var record = await _db.MutationOperations
            .AsNoTracking()
            .Where(operation =>
                operation.UserId == userId &&
                operation.OperationId == operationId)
            .Select(operation => new
            {
                Operation = operation,

                Authorized =
                    _db.Users.Any(user =>
                        user.UserId == userId &&
                        user.IsActive &&
                        user.Role == UserRole.Traveler &&
                        !_db.AccountRestrictions.Any(restriction =>
                            restriction.UserId == user.UserId &&
                            restriction.EndedAt == null))

                    && _db.Connections.Any(connection =>
                        connection.ConnectionId ==
                            operation.ConnectionId &&

                        (connection.UserLowId == userId ||
                         connection.UserHighId == userId) &&

                        (
                            (
                                operation.OperationType == "DeleteForMe" ||
                                operation.OperationType == "ClearChat" ||
                                operation.OperationType == "DeleteChat"
                            )
                            ||
                            (
                                operation.OperationType == "DeleteForEveryone" &&
                                !_db.Blocks.Any(block =>
                            (block.BlockerId ==
                                connection.UserLowId &&
                             block.BlockedId ==
                                connection.UserHighId)
                            ||
                            (block.BlockerId ==
                                connection.UserHighId &&
                             block.BlockedId ==
                                connection.UserLowId)))))

                    && (
                        operation.OperationType ==
                            "DeleteForMe"
                        ||
                        operation.OperationType ==
                            "DeleteForEveryone"
                        ||
                        operation.OperationType ==
                            "ClearChat"
                        ||
                        operation.OperationType ==
                            "DeleteChat"
                    )

                    && (
                        (
                            (operation.OperationType ==
                                "ClearChat" ||
                             operation.OperationType ==
                                "DeleteChat") &&

                            operation.TargetMessageId == null
                        )
                        ||
                        (
                            (operation.OperationType ==
                                "DeleteForMe" ||
                             operation.OperationType ==
                                "DeleteForEveryone") &&

                            operation.TargetMessageId != null &&

                            _db.Messages.Any(message =>
                                message.MessageId ==
                                    operation.TargetMessageId &&

                                message.ConnectionId ==
                                    operation.ConnectionId &&

                                _db.Connections.Any(connection =>
                                    connection.ConnectionId ==
                                        message.ConnectionId &&

                                    (message.SenderId ==
                                        connection.UserLowId ||
                                     message.SenderId ==
                                        connection.UserHighId)) &&

                                (operation.OperationType !=
                                    "DeleteForEveryone" ||
                                 message.SenderId == userId))
                        )
                    )
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (record is null)
            return null;

        if (!record.Authorized)
        {
            throw new UnauthorizedAccessException(
                "Committed operation access denied.");
        }

        return record.Operation;
    }

    private static string ReadStoredHash(
        MutationOperation operation)
    {
        if (operation.RequestHash is null ||
            operation.RequestHash.Length != 32)
        {
            throw new InvalidOperationException(
                "Stored operation fingerprint is invalid.");
        }

        return Convert.ToHexString(
            operation.RequestHash).ToLowerInvariant();
    }

    private static MutationResultDto ReadValidatedResult(
        MutationOperation operation)
    {
        MutationResultDto? result;

        try
        {
            result = JsonSerializer
                .Deserialize<MutationResultDto>(
                    operation.ResultJson,
                    JsonOptions);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "Stored operation result is invalid.");
        }

        if (result is null ||
            result.OperationId != operation.OperationId ||
            result.ConnectionId != operation.ConnectionId ||
            result.MessageId != operation.TargetMessageId ||
            result.ConnectionId == Guid.Empty ||
            result.OperationId == Guid.Empty ||
            result.CompletedAt == default ||
            result.CompletedAt.Kind != DateTimeKind.Utc ||
            result.CompletedAt != operation.CreatedAt.UtcDateTime ||
            result.CutoffSequence != operation.FixedCutoffSequence ||

            !string.Equals(
                result.OperationType,
                operation.OperationType,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Committed operation metadata is inconsistent.");
        }

        if (result.MessageVersion is not null &&
            result.MessageVersion.Length != 8)
        {
            throw new InvalidOperationException(
                "Stored message version is invalid.");
        }

        if (result.PreferenceVersion is not null &&
            result.PreferenceVersion.Length != 8)
        {
            throw new InvalidOperationException(
                "Stored preference version is invalid.");
        }

        bool chatMutation =
            operation.OperationType == "ClearChat" ||
            operation.OperationType == "DeleteChat";

        if (chatMutation &&
            (!operation.FixedCutoffSequence.HasValue ||
             operation.FixedCutoffSequence.Value < 0))
        {
            throw new InvalidOperationException(
                "Stored clear-history boundary is invalid.");
        }

        if (!chatMutation &&
            operation.FixedCutoffSequence.HasValue)
        {
            throw new InvalidOperationException(
                "Unexpected message mutation cutoff.");
        }

        return result;
    }

    public async Task<bool> OperationExistsAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default)
    {
        return await FindAuthorizedAsync(
            userId,
            operationId,
            cancellationToken) is not null;
    }

    public async Task<string?> GetRequestHashAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default)
    {
        var operation = await FindAuthorizedAsync(
            userId,
            operationId,
            cancellationToken);

        return operation is null
            ? null
            : ReadStoredHash(operation);
    }

    /// <summary>
    /// Legacy internal metadata accessor.
    /// Not an idempotent replay entry point.
    ///
    /// Returns only validated DTO fields, never raw stored JSON.
    /// </summary>
    public async Task<string?> GetOperationResultAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default)
    {
        var operation = await FindAuthorizedAsync(
            userId,
            operationId,
            cancellationToken);

        if (operation is null)
            return null;

        return JsonSerializer.Serialize(
            ReadValidatedResult(operation),
            JsonOptions);
    }

    public async Task<MutationResultDto?>
        GetAuthorizedCommittedResultAsync(
            Guid userId,
            Guid operationId,
            string requestHash,
            CancellationToken cancellationToken = default)
    {
        byte[] incomingHash =
            ConnectMeFingerprint.ToDatabaseBytes(
                requestHash);

        var operation = await FindAuthorizedAsync(
            userId,
            operationId,
            cancellationToken);

        if (operation is null)
            return null;

        // Validate the persisted binary fingerprint first.
        _ = ReadStoredHash(operation);

        if (!CryptographicOperations.FixedTimeEquals(
                operation.RequestHash,
                incomingHash))
        {
            throw new InvalidOperationException(
                "The operation ID was already used for a different request.");
        }

        return ReadValidatedResult(operation);
    }

    public async Task<long?> GetFixedCutoffSequenceAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default)
    {
        var operation = await FindAuthorizedAsync(
            userId,
            operationId,
            cancellationToken);

        return operation is null
            ? null
            : ReadValidatedResult(operation).CutoffSequence;
    }
}
