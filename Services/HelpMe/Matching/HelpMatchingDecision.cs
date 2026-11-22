namespace Solo_Mate_backend.Services.HelpMe.Matching;

public sealed record HelpMatchingDecision
{
    public required HelpMatchingAction Action { get; init; }

    public int? NextRound { get; init; }

    public double? SearchRadiusKm { get; init; }

    public DateTimeOffset? MatchingDeadline { get; init; }

    public DateTimeOffset? LatestOfferExpiry { get; init; }
}
