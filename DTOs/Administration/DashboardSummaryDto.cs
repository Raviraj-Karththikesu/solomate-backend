namespace Solo_Mate_backend.DTOs.Administration;

/// <summary>
/// Admin dashboard figures. Fields are only ever appended, so older admin sites keep working.
/// </summary>
public sealed class DashboardSummaryDto
{
    public int TotalUsers { get; init; }

    /// <summary>Businesses waiting for an admin decision.</summary>
    public int PendingProviders { get; init; }

    /// <summary>Listings waiting for an admin decision.</summary>
    public int PendingListings { get; init; }

    /// <summary>Reports that are open or being reviewed.</summary>
    public int OpenReports { get; init; }

    /// <summary>Accounts that are currently suspended.</summary>
    public int SuspendedUsers { get; init; }

    public int Travelers { get; init; }
    public int ServiceProviders { get; init; }

    public int ActiveHelpRequests { get; init; }

    /// <summary>Active requests that still have no helper after five minutes.</summary>
    public int HelpRequestsWaitingTooLong { get; init; }

    public int ActivePlaces { get; init; }
    public int ActivePlacesWithoutPhotos { get; init; }
    public int ActivePlacesWithoutInterests { get; init; }

    public int TripsCreatedLast7Days { get; init; }
}
