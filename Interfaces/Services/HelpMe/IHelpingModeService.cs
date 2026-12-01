using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

public interface IHelpingModeService
{
    Task<HelpingModeResponseDto> GetAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken);

    Task<HelpingModeResponseDto> UpdateAsync(
        Guid authenticatedUserId,
        UpdateHelpingModeRequestDto request,
        CancellationToken cancellationToken);

    /// <summary>The caller's availability and its current version (needed for the next update).</summary>
    Task<HelperAvailabilityResponseDto> GetAvailabilityAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken);

    Task<HelperAvailabilityResponseDto> UpdateAvailabilityAsync(
        Guid authenticatedUserId,
        UpdateHelperAvailabilityRequestDto request,
        CancellationToken cancellationToken);
}
