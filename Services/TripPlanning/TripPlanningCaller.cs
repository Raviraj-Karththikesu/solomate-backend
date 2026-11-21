using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed class TripPlanningCaller
    : ITripPlanningCaller
{
    private readonly AppDbContext _context;

    public TripPlanningCaller(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Guid?> ResolveTravelerUserIdAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (principal.Identity is not ClaimsIdentity identity ||
            !identity.IsAuthenticated)
        {
            return null;
        }

        if (!identity.HasClaim(
                identity.RoleClaimType,
                "TRAVELER"))
        {
            return null;
        }

        var subjectClaims = identity.Claims
            .Where(c =>
                c.Type == "sub" ||
                c.Type == ClaimTypes.NameIdentifier)
            .ToArray();

        if (subjectClaims.Length == 0)
        {
            return null;
        }

        Guid? resolvedUserId = null;

        foreach (var claim in subjectClaims)
        {
            if (!Guid.TryParse(
                    claim.Value,
                    out Guid parsedId) ||
                parsedId == Guid.Empty)
            {
                return null;
            }

            if (resolvedUserId.HasValue &&
                resolvedUserId.Value != parsedId)
            {
                return null;
            }

            resolvedUserId = parsedId;
        }

        if (resolvedUserId is not Guid userId)
        {
            return null;
        }

        bool validTraveler =
            await _context.Users
                .AsNoTracking()
                .AnyAsync(user =>
                    user.UserId == userId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler,
                    cancellationToken);

        return validTraveler
            ? userId
            : null;
    }
}
