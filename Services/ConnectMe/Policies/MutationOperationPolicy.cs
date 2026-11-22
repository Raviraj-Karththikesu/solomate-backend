using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class MutationOperationPolicy
{
    private readonly IMutationOperationRepository _repository;
    private readonly IConnectionRequestRepository _accountRepository;

    public MutationOperationPolicy(
        IMutationOperationRepository repository,
        IConnectionRequestRepository accountRepository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));

        _accountRepository = accountRepository
            ?? throw new ArgumentNullException(
                nameof(accountRepository));
    }

    public async Task<bool> IsReplayAsync(
        Guid currentUserId,
        Guid operationId,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        if (currentUserId == Guid.Empty ||
            operationId == Guid.Empty)
        {
            throw new ValidationException(
                "Valid user and operation IDs are required.");
        }

        if (string.IsNullOrWhiteSpace(requestHash))
        {
            throw new ValidationException(
                "A valid request hash is required.");
        }

        if (!await _accountRepository.IsActiveTravelerAsync(
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        bool operationExists =
            await _repository.OperationExistsAsync(
                currentUserId,
                operationId,
                cancellationToken);

        if (!operationExists)
        {
            return false;
        }

        string? existingHash =
            await _repository.GetRequestHashAsync(
                currentUserId,
                operationId,
                cancellationToken);

        if (string.IsNullOrWhiteSpace(existingHash))
        {
            throw new InvalidOperationException(
                "Stored operation metadata is unavailable.");
        }

        if (!string.Equals(
            existingHash,
            requestHash,
            StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The operation ID was already used for a different request.");
        }

        MutationResultDto? result =
            await _repository.GetAuthorizedCommittedResultAsync(
                currentUserId,
                operationId,
                requestHash,
                cancellationToken);

        if (result is null)
        {
            throw new InvalidOperationException(
                "The operation has no authorized committed result.");
        }

        if (result.OperationId != operationId ||
            result.ConnectionId == Guid.Empty ||
            result.CompletedAt == default ||
            result.CompletedAt.Kind != DateTimeKind.Utc ||
            string.IsNullOrWhiteSpace(result.OperationType))
        {
            throw new InvalidOperationException(
                "The committed operation result is invalid.");
        }

        return true;
    }
}