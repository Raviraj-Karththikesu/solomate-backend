using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

public sealed record HelpMeActorRecord(
    Guid UserId,
    bool Exists,
    bool IsTraveler,
    bool IsActive,
    bool IsRestricted);

public sealed record HelpAssignmentView(
    HelpAssignment Assignment,
    Guid RequesterUserId,
    string HelperDisplayName);

public sealed record HelpOfferView(
    HelpOffer Offer,
    HelpRequest Request);

public sealed record HelpPreferenceRecord(
    bool HelpingModeEnabled,
    DateTimeOffset UpdatedAtUtc);

/// <summary>
/// HelpMe persistence operations that the original snapshot contracts do not
/// cover: creation, read models, actor eligibility, preferences, availability
/// and transactional staging. All mutations participate in the caller's
/// IHelpMeUnitOfWork transaction; nothing here commits on its own.
/// </summary>
public interface IHelpMeLifecycleRepository
{
    Task<HelpMeActorRecord> GetActorAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> HasBlockRelationshipAsync(Guid firstUserId, Guid secondUserId, CancellationToken cancellationToken);

    Task<HelpRequest?> FindRequestAsync(Guid requestId, CancellationToken cancellationToken);

    Task<IReadOnlyList<HelpRequest>> GetRequestsByRequesterAsync(Guid requesterUserId, CancellationToken cancellationToken);

    Task<HelpAssignmentView?> FindAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken);

    Task<HelpAssignmentView?> FindAssignmentByRequestAsync(Guid requestId, CancellationToken cancellationToken);

    Task<HelpOfferView?> FindOfferAsync(Guid offerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<HelpOfferView>> GetPendingOffersForHelperAsync(
        Guid helperUserId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<HelpStatusHistory>> GetHistoryAsync(Guid requestId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetMatchingRequestIdsAsync(int maximum, CancellationToken cancellationToken);

    Task<int> CountPendingValidOffersAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<int> ExpirePendingOffersAsync(Guid requestId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<bool> TrySetMatchingRoundAsync(
        Guid requestId, byte[] expectedRowVersion, int round, bool moveToWaitingAcceptance,
        DateTimeOffset now, CancellationToken cancellationToken);

    Task<HelpPreferenceRecord?> GetPreferenceAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> TrySetHelpingModeAsync(
        Guid userId, bool enabled, DateTimeOffset expectedUpdatedAtUtc, DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<HelperAvailability?> FindAvailabilityAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Inserts when expectedRowVersion is null, otherwise updates with optimistic concurrency.</summary>
    Task<bool> TryWriteAvailabilityAsync(
        HelperAvailability desired, byte[]? expectedRowVersion, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetHelperSkillsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Replace-all semantics inside the caller's transaction.</summary>
    Task ReplaceHelperSkillsAsync(Guid userId, IReadOnlyCollection<string> categoryCodes, DateTimeOffset now,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken);

    void AddRequest(HelpRequest request);

    void AddOffer(HelpOffer offer);

    void AddAssignment(HelpAssignment assignment);

    void AddHistory(HelpStatusHistory history);

    void StageOutboxEvent(OutboxEvent outboxEvent);
}
