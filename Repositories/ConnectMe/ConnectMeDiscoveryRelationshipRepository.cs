using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Services.ConnectMe.Policies;

namespace Solo_Mate_backend.Repositories.ConnectMe;

public sealed class ConnectMeDiscoveryRelationshipRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeDiscoveryProjectionRepository _projection;

    public ConnectMeDiscoveryRelationshipRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));

        _projection =
            new ConnectMeDiscoveryProjectionRepository(db);
    }

    public async Task<string> GetStatusAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        var pair = CanonicalTravelerPair.Order(
            actorId, travelerId);

        var profile = await _projection.GetAuthorizedProfileAsync(
            actorId, travelerId, cancellationToken);

        if (profile is null)
            throw new UnauthorizedAccessException(
                "Traveler profile is unavailable.");

        var status = await _db.Connections.AsNoTracking()
            .Where(connection =>
                connection.UserLowId == pair.UserLowId &&
                connection.UserHighId == pair.UserHighId)
            .Select(connection => connection.Status)
            .SingleOrDefaultAsync(cancellationToken);

        if (status == "Active")
            return "Active";

        bool pending = await _db.ConnectionRequests
            .AsNoTracking()
            .AnyAsync(request =>
                request.Status == "Pending" &&
                (
                    (request.SenderId == actorId &&
                     request.RecipientId == travelerId) ||
                    (request.RecipientId == actorId &&
                     request.SenderId == travelerId)
                ),
                cancellationToken);

        return pending
            ? "Pending"
            : status == "Disconnected"
                ? "Disconnected"
                : "None";
    }
}