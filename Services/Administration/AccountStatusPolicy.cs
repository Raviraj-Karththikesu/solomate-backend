using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Administration.Policies;

namespace Solo_Mate_backend.Services.Administration;

public sealed record AccountStatusPolicy(bool RestorationApproved = false)
{
    internal const string Suspended = "UserSuspended";
    internal const string Reactivated = "UserReactivated";
    internal const string UserTarget = "User";

    public void Validate(Guid actor, User target, UserStatusRequest request, AccountRestriction? open)
    {
        // Built-in chat accounts (@solomate.local) are not people; administrators cannot be suspended here.
        if (actor == target.UserId || target.Role is not (UserRole.Traveler or UserRole.ServiceProvider) ||
            target.Email.EndsWith("@solomate.local", StringComparison.OrdinalIgnoreCase))
            throw new AdminRequestException(AdminFailure.Forbidden);
        if (!ReportConcurrencyPolicy.VersionsMatch(target.RowVersion, request.ExpectedVersion))
            throw new AdminRequestException(AdminFailure.Conflict);
        if (request.TargetStatus is not ("Restricted" or "Active"))
            throw new AdminRequestException(AdminFailure.InvalidInput);
        var suspend = request.TargetStatus == "Restricted";
        bool validTransition = suspend
            ? target.IsActive && open == null
            // An account switched off without a recorded restriction (seeded or by hand) has nothing to end.
            : !target.IsActive && (open == null || (open.UserId == target.UserId && open.EndedAt == null));
        if (!validTransition)
            throw new AdminRequestException(AdminFailure.Conflict);
        if (!suspend && !RestorationApproved)
            throw new AdminRequestException(AdminFailure.Unavailable);
    }

    // The audit links this exact user update to this exact restriction insert.
    // Subsequent writes to either row invalidate the proof, including a second disable.
    public static string SuspensionCorrelation(User user, AccountRestriction restriction)
    {
        if (restriction.RestrictionId == Guid.Empty || restriction.UserId != user.UserId ||
            !ReportConcurrencyPolicy.IsValidVersion(user.RowVersion) ||
            !ReportConcurrencyPolicy.IsValidVersion(restriction.RowVersion))
            throw new AdminRequestException(AdminFailure.Conflict);

        return $"{restriction.RestrictionId:N}:{Convert.ToHexString(user.RowVersion)}:{Convert.ToHexString(restriction.RowVersion)}";
    }
}
