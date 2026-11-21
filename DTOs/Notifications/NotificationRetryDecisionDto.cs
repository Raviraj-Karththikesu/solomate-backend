namespace Solo_Mate_backend.DTOs.Notifications;

/// <summary>
/// Internal delivery policy result.
/// Does not perform persistence or provider dispatch.
/// </summary>
public sealed class NotificationRetryDecisionDto
{
    public required string FinalStatus { get; init; }

    public string? ErrorCode { get; init; }

    public DateTime? NextAttemptAt { get; init; }

    public bool DeactivateRegistration { get; init; }

    public bool RequiresOperatorReview { get; init; }

    public bool ShouldRetry => NextAttemptAt.HasValue;
}