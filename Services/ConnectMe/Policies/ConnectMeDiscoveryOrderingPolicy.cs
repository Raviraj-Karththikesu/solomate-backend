using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Security;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

/// <summary>
/// Implements the approved deterministic discovery ordering.
///
/// Callers must apply account eligibility, discovery visibility,
/// blocking and authorized search filters before pagination.
///
/// Cursor protection reuses the existing signed cursor mechanism.
/// </summary>
public sealed class ConnectMeDiscoveryOrderingPolicy
{
    private const string CursorPurpose = "connectme.discovery.v1";

    private readonly ConnectMeCursorProtector _protector;

    public ConnectMeDiscoveryOrderingPolicy(
        ConnectMeCursorProtector protector)
    {
        _protector = protector ??
            throw new ArgumentNullException(nameof(protector));
    }

    public sealed record OrderingKey(
        Guid UserId,
        bool HasSufficientInterests,
        int? MatchPercentage,
        int SharedInterestCount);

    private sealed record CursorPayload(
        int Version,
        string FilterScope,
        OrderingKey LastReturned);

    private static ValidationException InvalidCursor()
    {
        return new ValidationException(
            "Invalid discovery pagination cursor.");
    }

    public static OrderingKey CreateKey(
        Guid userId,
        ConnectMeInterestMatchingPolicy.MatchResult match)
    {
        ArgumentNullException.ThrowIfNull(match);

        var key = new OrderingKey(
            userId,
            match.HasSufficientInterests,
            match.MatchPercentage,
            match.SharedInterestCount);

        ValidateKey(key);

        return key;
    }

    private static void ValidateKey(OrderingKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (key.UserId == Guid.Empty ||
            key.SharedInterestCount < 0 ||
            key.HasSufficientInterests !=
                key.MatchPercentage.HasValue ||
            key.MatchPercentage is < 0 or > 100 ||
            (!key.HasSufficientInterests &&
                key.SharedInterestCount != 0) ||
            (key.MatchPercentage is > 0 &&
                key.SharedInterestCount == 0))
        {
            throw new ValidationException(
                "Invalid discovery ordering values.");
        }
    }

    /// <summary>
    /// Negative result means left must appear before right.
    /// No additional ranking criteria are used.
    /// </summary>
    public static int Compare(
        OrderingKey left,
        OrderingKey right)
    {
        ValidateKey(left);
        ValidateKey(right);

        int comparison =
            right.HasSufficientInterests.CompareTo(
                left.HasSufficientInterests);

        if (comparison != 0)
            return comparison;

        comparison = Nullable.Compare(
            right.MatchPercentage,
            left.MatchPercentage);

        if (comparison != 0)
            return comparison;

        comparison =
            right.SharedInterestCount.CompareTo(
                left.SharedInterestCount);

        if (comparison != 0)
            return comparison;

        return left.UserId.CompareTo(right.UserId);
    }

    public static IReadOnlyList<T> Order<T>(
        IEnumerable<T> candidates,
        Func<T, OrderingKey> keySelector)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(keySelector);

        var entries = candidates.Select(
            candidate =>
            {
                var key = keySelector(candidate);

                ValidateKey(key);

                return (Candidate: candidate, Key: key);
            })
            .ToList();

        if (entries.Select(x => x.Key.UserId)
            .Distinct().Count() != entries.Count)
        {
            throw new ValidationException(
                "Duplicate discovery traveler identifier.");
        }

        return entries
            .OrderBy(
                x => x.Key,
                Comparer<OrderingKey>.Create(Compare))
            .Select(x => x.Candidate)
            .ToArray();
    }

    /// <summary>
    /// Fingerprint of the validated request filters.
    /// Cursor itself is intentionally excluded.
    /// </summary>
    private static string CreateFilterScope(
        TravelerSearchRequestDto request)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                Version = 1,
                request.SearchTerm,
                request.Country,

                InterestIds = request.InterestIds
                    .OrderBy(id => id)
                    .ToArray(),

                request.TripId,
                request.VerifiedOnly,
                request.MinimumMatchPercentage,
                request.Limit
            });

        return Convert.ToHexString(
            SHA256.HashData(data));
    }

    public string CreateCursor(
        Guid actorId,
        TravelerSearchRequestDto request,
        OrderingKey lastReturned)
    {
        TravelerDiscoveryValidator.ValidateSearch(
            actorId, request);

        ValidateKey(lastReturned);

        if (actorId == lastReturned.UserId)
            throw InvalidCursor();

        string payload = JsonSerializer.Serialize(
            new CursorPayload(
                1,
                CreateFilterScope(request),
                lastReturned));

        return _protector.Protect(
            CursorPurpose,
            actorId,
            null,
            payload);
    }

    public OrderingKey ReadCursor(
        Guid actorId,
        TravelerSearchRequestDto request)
    {
        TravelerDiscoveryValidator.ValidateSearch(
            actorId, request);

        if (string.IsNullOrWhiteSpace(request.Cursor))
            throw InvalidCursor();

        string json = _protector.Unprotect(
            request.Cursor,
            CursorPurpose,
            actorId,
            null);

        try
        {
            var payload =
                JsonSerializer.Deserialize<CursorPayload>(
                    json);

            if (payload is null ||
                payload.Version != 1 ||
                payload.LastReturned is null ||
                payload.LastReturned.UserId == actorId ||
                !string.Equals(
                    payload.FilterScope,
                    CreateFilterScope(request),
                    StringComparison.Ordinal))
            {
                throw InvalidCursor();
            }

            ValidateKey(payload.LastReturned);

            return payload.LastReturned;
        }
        catch (JsonException)
        {
            throw InvalidCursor();
        }
    }

    public static bool IsAfterCursor(
        OrderingKey candidate,
        OrderingKey cursor)
    {
        return Compare(candidate, cursor) > 0;
    }
}
