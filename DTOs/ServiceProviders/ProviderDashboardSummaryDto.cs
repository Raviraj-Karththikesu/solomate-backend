namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class ProviderDashboardSummaryDto
{
    public Guid ProviderId { get; init; }

    public string BusinessName { get; init; }
        = string.Empty;

    public string ProfileStatus { get; init; }
        = string.Empty;

    public int TotalListings { get; init; }

    public int DraftListings { get; init; }

    public int PendingReviewListings { get; init; }

    public int PublishedListings { get; init; }

    public int ChangesRequestedListings { get; init; }

    public int RejectedListings { get; init; }

    public int ArchivedListings { get; init; }

    public int UnpublishedListings { get; init; }
}
