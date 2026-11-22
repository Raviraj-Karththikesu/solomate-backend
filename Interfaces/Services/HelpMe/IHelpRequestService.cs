using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

public interface IHelpRequestService
{
    Task<HelpRequestResponseDto> CreateAsync(
        Guid authenticatedUserId,
        CreateHelpRequestDto request,
        CancellationToken cancellationToken);

    Task<HelpRequestResponseDto> GetAsync(
        Guid authenticatedUserId,
        Guid requestId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<HelpRequestResponseDto>> GetMyRequestsAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Delegates requester cancellation to the centralized
    /// IHelpCancellationService implementation.
    ///
    /// Implementations must not introduce independent
    /// cancellation authorization or mutation logic.
    ///
    /// A successful response must be derived from the
    /// authorized committed cancellation result.
    /// </summary>

    Task<HelpRequestResponseDto> CancelAsync(
        Guid authenticatedUserId,
        CancelHelpRequestDto request,
        CancellationToken cancellationToken);

    Task<HelpRequestResponseDto> CompleteAsync(
        Guid authenticatedUserId,
        CompleteHelpRequestDto request,
        CancellationToken cancellationToken);
}
