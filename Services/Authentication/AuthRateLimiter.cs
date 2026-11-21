using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class AuthRateLimiter : IAuthRateLimiter
{
    private readonly object _syncLock = new();

    private readonly AuthRateLimitRule[] _rules;

    private readonly TimeProvider _timeProvider;

    private readonly Dictionary<RateLimitKey, RateLimitBucket>
        _buckets = new();

    private const int MaximumBuckets = 100_000;

    private DateTimeOffset _nextCleanup =
        DateTimeOffset.MinValue;

    public AuthRateLimiter(
        AuthRateLimitOptions options,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        options.Validate();

        _rules = options.Rules.ToArray();
        _timeProvider = timeProvider;
    }

    public Task<AuthRateLimitResult> AcquireAsync(
        AuthRateLimitRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        if (!Enum.IsDefined(request.Operation))
        {
            throw new ArgumentException(
                "Invalid authentication operation.");
        }

        if (string.IsNullOrWhiteSpace(request.IpAddressKey))
        {
            throw new ArgumentException(
                "Mandatory IP identifier is missing.");
        }

        lock (_syncLock)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var now = _timeProvider.GetUtcNow();

            CleanupExpiredBuckets(now);

            var applicableRules = _rules
                .Where(rule =>
                    rule.Operation == request.Operation)
                .ToArray();

            var pending = new List<(
                RateLimitKey Key,
                AuthRateLimitRule Rule)>();

            TimeSpan? retryAfter = null;

            foreach (var rule in applicableRules)
            {
                var identifier = ResolveIdentifier(
                    request,
                    rule.Dimension);

                if (string.IsNullOrWhiteSpace(identifier))
                {
                    continue;
                }

                if (identifier.Length > 256)
                {
                    throw new ArgumentException(
                        "Invalid rate-limit identifier.");
                }

                var key = new RateLimitKey(
                    request.Operation,
                    rule.Dimension,
                    identifier);

                pending.Add((key, rule));

                if (_buckets.TryGetValue(key, out var bucket) &&
                    bucket.ExpiresAt > now &&
                    bucket.Count >= rule.PermitLimit)
                {
                    var remaining = bucket.ExpiresAt - now;

                    if (retryAfter is null ||
                        remaining > retryAfter.Value)
                    {
                        retryAfter = remaining;
                    }
                }
            }

            if (pending.Count == 0)
            {
                throw new InvalidOperationException(
                    "No applicable rate-limit identifiers.");
            }

            if (retryAfter.HasValue)
            {
                return Task.FromResult(
                    new AuthRateLimitResult
                    {
                        IsAllowed = false,
                        RetryAfter = retryAfter
                    });
            }

            var requiredBuckets = pending.Count(item =>
                !_buckets.ContainsKey(item.Key));

            if (_buckets.Count + requiredBuckets >
                MaximumBuckets)
            {
                return Task.FromResult(
                    new AuthRateLimitResult
                    {
                        IsAllowed = false,
                        RetryAfter = TimeSpan.FromMinutes(1)
                    });
            }

            foreach (var item in pending)
            {
                if (!_buckets.TryGetValue(
                        item.Key,
                        out var bucket) ||
                    bucket.ExpiresAt <= now)
                {
                    bucket = new RateLimitBucket
                    {
                        Count = 0,
                        ExpiresAt = now.Add(item.Rule.Window)
                    };

                    _buckets[item.Key] = bucket;
                }

                bucket.Count++;
            }

            return Task.FromResult(
                new AuthRateLimitResult
                {
                    IsAllowed = true
                });
        }
    }

    private static string? ResolveIdentifier(
        AuthRateLimitRequest request,
        AuthRateLimitDimension dimension)
    {
        return dimension switch
        {
            AuthRateLimitDimension.Account =>
                request.UserId is Guid userId &&
                userId != Guid.Empty
                    ? userId.ToString("N")
                    : null,

            AuthRateLimitDimension.Destination =>
                request.DestinationKey,

            AuthRateLimitDimension.SessionFamily =>
                request.SessionFamilyId is Guid familyId &&
                familyId != Guid.Empty
                    ? familyId.ToString("N")
                    : null,

            AuthRateLimitDimension.IpAddress =>
                request.IpAddressKey,

            _ => throw new ArgumentOutOfRangeException(
                nameof(dimension))
        };
    }

    private void CleanupExpiredBuckets(
        DateTimeOffset now)
    {
        if (now < _nextCleanup)
        {
            return;
        }

        var expiredKeys = _buckets
            .Where(item => item.Value.ExpiresAt <= now)
            .Select(item => item.Key)
            .ToArray();

        foreach (var key in expiredKeys)
        {
            _buckets.Remove(key);
        }

        _nextCleanup = now.AddMinutes(1);
    }

    private readonly record struct RateLimitKey(
        AuthRateLimitOperation Operation,
        AuthRateLimitDimension Dimension,
        string Identifier);

    private sealed class RateLimitBucket
    {
        public int Count { get; set; }

        public DateTimeOffset ExpiresAt { get; init; }
    }
}
