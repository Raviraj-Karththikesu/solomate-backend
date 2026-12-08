using Solo_Mate_backend.DTOs.PackChecker;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IPackCheckerService
{
    Task<PackListResponse> ReadAsync(Guid travelerId, CancellationToken ct);
    Task<PackListResponse> SaveAsync(Guid travelerId, SavePackRequest request, CancellationToken ct);
}
