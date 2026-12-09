namespace Solo_Mate_backend.DTOs.Administration;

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
}
