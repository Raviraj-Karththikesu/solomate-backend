using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

public interface IHelperDiscoveryService
{
    Task<IReadOnlyList<NearbyHelperResponseDto>> DiscoverAsync(
        Guid authenticatedUserId,
        DiscoverHelpersRequestDto request,
        CancellationToken cancellationToken);
}
