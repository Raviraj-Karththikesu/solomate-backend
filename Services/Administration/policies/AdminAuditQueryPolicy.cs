using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Services.Administration.Policies;

public static class AdminAuditQueryPolicy
{
    public static IReadOnlyList<string> Validate(
        AdminAuditListQuery query,
        IReadOnlySet<string> approvedActions,
        IReadOnlySet<string> approvedTargetTypes)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(approvedActions);
        ArgumentNullException.ThrowIfNull(approvedTargetTypes);

        var errors = new List<string>();

        if (query.Page < 1)
        {
            errors.Add("Page must be at least 1.");
        }

        if (query.PageSize < 1 || query.PageSize > 100)
        {
            errors.Add("PageSize must be between 1 and 100.");
        }

        if (query.Page >= 1 &&
            query.PageSize >= 1 &&
            ((long)query.Page - 1) * query.PageSize > int.MaxValue)
        {
            errors.Add("Pagination offset is too large.");
        }

        if (query.SortBy is not
            ("CreatedAt" or "Action" or "TargetType"))
        {
            errors.Add("Invalid sorting field.");
        }

        if (query.SortDirection is not ("asc" or "desc"))
        {
            errors.Add("SortDirection must be asc or desc.");
        }

        if (query.ActorUserId == Guid.Empty)
        {
            errors.Add("ActorUserId must be valid.");
        }

        if (query.TargetId == Guid.Empty)
        {
            errors.Add("TargetId must be valid.");
        }

        if (query.FromUtc.HasValue &&
            query.FromUtc.Value.Offset != TimeSpan.Zero)
        {
            errors.Add("FromUtc must use UTC.");
        }

        if (query.ToUtc.HasValue &&
            query.ToUtc.Value.Offset != TimeSpan.Zero)
        {
            errors.Add("ToUtc must use UTC.");
        }

        if (query.FromUtc.HasValue &&
            query.ToUtc.HasValue &&
            query.FromUtc.Value > query.ToUtc.Value)
        {
            errors.Add("FromUtc cannot be later than ToUtc.");
        }

        if (query.Action is not null &&
            (string.IsNullOrWhiteSpace(query.Action) ||
             !approvedActions.Contains(query.Action)))
        {
            errors.Add("Invalid audit action.");
        }

        if (query.TargetType is not null &&
            (string.IsNullOrWhiteSpace(query.TargetType) ||
             !approvedTargetTypes.Contains(query.TargetType)))
        {
            errors.Add("Invalid target type.");
        }

        return errors;
    }
}