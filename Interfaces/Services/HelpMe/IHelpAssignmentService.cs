using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

public interface IHelpAssignmentService
{
    Task<AssignmentResponseDto> GetAsync(
        Guid authenticatedUserId,
        Guid assignmentId,
        CancellationToken cancellationToken);

    Task<AssignmentResponseDto> UpdateProgressAsync(
        Guid authenticatedUserId,
        UpdateAssignmentProgressRequestDto request,
        CancellationToken cancellationToken);
}
