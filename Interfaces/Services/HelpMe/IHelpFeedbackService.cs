using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

public interface IHelpFeedbackService
{
    Task<HelpFeedbackResponseDto> SubmitAsync(
        Guid authenticatedUserId,
        SubmitHelpFeedbackRequestDto request,
        CancellationToken cancellationToken);

    Task<HelpFeedbackResponseDto?> GetAsync(
        Guid authenticatedUserId,
        Guid requestId,
        CancellationToken cancellationToken);
}
