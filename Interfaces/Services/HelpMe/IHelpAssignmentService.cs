using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

public interface IHelpAssignmentService
{
    Task<AssignmentResponseDto> GetAsync(
        Guid authenticatedUserId,
        Guid assignmentId,
        CancellationToken cancellationToken);

    /// <summary>The caller's own assignments that are still in progress (as the helper).</summary>
    Task<IReadOnlyList<AssignmentResponseDto>> GetMineAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken);

    Task<AssignmentResponseDto> UpdateProgressAsync(
        Guid authenticatedUserId,
        UpdateAssignmentProgressRequestDto request,
        CancellationToken cancellationToken);
}
