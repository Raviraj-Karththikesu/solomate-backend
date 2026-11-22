using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Services;

public interface ITripPlanningCaller
{
    Task<Guid?> ResolveTravelerUserIdAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
