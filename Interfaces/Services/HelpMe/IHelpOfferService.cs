using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

public interface IHelpOfferService
{
    Task<IReadOnlyList<HelpOfferResponseDto>> GetMyPendingOffersAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken);

    Task<HelpOfferResponseDto> GetAsync(
        Guid authenticatedUserId,
        Guid offerId,
        CancellationToken cancellationToken);

    Task<HelpOfferResponseDto> RespondAsync(
        Guid authenticatedUserId,
        RespondToHelpOfferRequestDto request,
        CancellationToken cancellationToken);
}
