using System.Linq.Expressions;

namespace Solo_Mate_backend.Services.Administration.Policies;

public static class ReportListOrderingPolicy
{
    // Apply to the authorized, filtered query before pagination.
    // ReportId is the unique tie-breaker for equal timestamps.
    public static IOrderedQueryable<T> Apply<T, TCreatedAt>(
        IQueryable<T> source,
        Expression<Func<T, TCreatedAt>> createdAt,
        Expression<Func<T, Guid>> reportId,
        string sort)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(createdAt);
        ArgumentNullException.ThrowIfNull(reportId);

        return sort switch
        {
            "newest" => source.OrderByDescending(createdAt)
                .ThenByDescending(reportId),
            "oldest" => source.OrderBy(createdAt)
                .ThenBy(reportId),
            _ => throw new ArgumentException("Invalid report sort.", nameof(sort))
        };
    }
}
