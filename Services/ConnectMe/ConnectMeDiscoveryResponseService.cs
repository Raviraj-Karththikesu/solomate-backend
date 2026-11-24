using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe;

public sealed class ConnectMeDiscoveryResponseService
{
    private readonly ConnectMeDiscoveryApplicationService _discovery;
    private readonly ConnectMeDiscoveryRelationshipRepository _relationships;
    private readonly ConnectMeDiscoveryProjectionRepository _projection;

    public ConnectMeDiscoveryResponseService(
        ConnectMeDiscoveryApplicationService discovery,
        ConnectMeDiscoveryRelationshipRepository relationships,
        ConnectMeDiscoveryProjectionRepository projection)
    {
        _discovery = discovery ??
            throw new ArgumentNullException(nameof(discovery));

        _relationships = relationships ??
            throw new ArgumentNullException(nameof(relationships));

        _projection = projection ??
            throw new ArgumentNullException(nameof(projection));
    }

    public async Task<TravelerDiscoveryPageDto>
        DiscoverTravelersAsync(
            Guid currentUserId,
            TravelerSearchRequestDto request,
            CancellationToken cancellationToken = default)
    {
        var page = await _discovery.SearchAsync(
            currentUserId, request, cancellationToken);

        var travelers = new List<TravelerDiscoveryDto>();

        foreach (var item in page.Travelers)
        {
            var status = await _relationships.GetStatusAsync(
                currentUserId, item.UserId, cancellationToken);

            travelers.Add(new TravelerDiscoveryDto
            {
                UserId = item.UserId,
                FullName = item.DisplayName,
                Country = item.CountryCode,
                ProfileImageUrl = null,
                Interests = item.Interests.ToList(),
                MatchPercentage = item.Match.MatchPercentage,
                EmailVerified = item.EmailVerified,
                ConnectionStatus = status
            });
        }

        var ids = travelers.Select(item => item.UserId)
            .ToArray();

        await _projection.EnsureEligibleActorAsync(
            currentUserId, cancellationToken);

        var visible = await Microsoft.EntityFrameworkCore
            .EntityFrameworkQueryableExtensions
            .ToListAsync(
                _projection.QueryDiscoverableTravelers(currentUserId)
                    .Where(item => ids.Contains(item.UserId))
                    .Select(item => item.UserId),
                cancellationToken);

        if (visible.Count != ids.Length)
            throw new UnauthorizedAccessException(
                "Discovery eligibility changed. Retry the search.");

        return new TravelerDiscoveryPageDto
        {
            Travelers = travelers,
            NextCursor = page.NextCursor,
            HasMore = page.HasMore
        };
    }

    public async Task<TravelerProfileDto?> GetTravelerAsync(
        Guid currentUserId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        var profile = await _discovery.GetProfileAsync(
            currentUserId, travelerId, cancellationToken);

        if (profile is null)
            return null;

        var status = await _relationships.GetStatusAsync(
            currentUserId, travelerId, cancellationToken);

        if (await _projection.GetAuthorizedProfileAsync(
                currentUserId, travelerId,
                cancellationToken) is null)
        {
            return null;
        }

        return new TravelerProfileDto
        {
            UserId = profile.UserId,
            FullName = profile.DisplayName,
            Country = profile.CountryCode,
            Bio = profile.Bio,
            ProfileImageUrl = null,
            Interests = profile.Interests.ToList(),
            EmailVerified = profile.EmailVerified,
            MatchPercentage = profile.Match.MatchPercentage,
            ConnectionStatus = status
        };
    }
}