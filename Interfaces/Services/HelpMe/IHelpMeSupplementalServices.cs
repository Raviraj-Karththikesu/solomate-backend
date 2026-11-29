using Solo_Mate_backend.DTOs.HelpMe;
using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

public interface IHelpMeReferenceService
{
    HelpCategoriesResponseDto GetCategories();
}

public interface IHelpRequestTimelineService
{
    Task<IReadOnlyList<HelpStatusHistoryResponseDto>> GetEventsAsync(
        Guid authenticatedUserId, Guid requestId, CancellationToken cancellationToken);
}

public interface IHelperSkillService
{
    Task<HelperSkillsResponseDto> GetAsync(Guid authenticatedUserId, CancellationToken cancellationToken);

    Task<HelperSkillsResponseDto> ReplaceAsync(
        Guid authenticatedUserId, UpdateHelperSkillsRequestDto request, CancellationToken cancellationToken);
}

/// <summary>System matching step; invoked after request creation and by the matching worker.</summary>
public interface IHelpMatchingCoordinator
{
    Task AdvanceAsync(Guid requestId, CancellationToken cancellationToken);
}
