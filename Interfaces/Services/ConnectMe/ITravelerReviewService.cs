using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Services.ConnectMe;

public interface ITravelerReviewService
{
    Task<TravelerReviewResponseDto> CreateReviewAsync(
        Guid currentUserId,
        CreateTravelerReviewRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TravelerReviewPageDto> GetTravelerReviewsAsync(
        Guid currentUserId,
        Guid travelerId,
        string? cursor,
        int limit = 20,
        CancellationToken cancellationToken = default);
}