using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

/// <summary>
/// Authorized transactional personal conversation mutations.
///
/// Actor identity must originate from trusted authenticated
/// server context.
///
/// Existing preference mutations require the current
/// canonical eight-byte SQL rowversion.
/// </summary>
public interface IConnectMePersonalMutationRepository
{
    Task<MutationResultDto> DeleteForMeAsync(
        Guid actorId,
        Guid messageId,
        Guid operationId,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> ClearChatAsync(
        Guid actorId,
        Guid connectionId,
        ChatMutationRequestDto request,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> DeleteChatAsync(
        Guid actorId,
        Guid connectionId,
        ChatMutationRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ChatPreferencesResponseDto> UpdatePreferencesAsync(
        Guid actorId,
        Guid connectionId,
        VersionedChatPreferencesRequestDto request,
        CancellationToken cancellationToken = default);
}
