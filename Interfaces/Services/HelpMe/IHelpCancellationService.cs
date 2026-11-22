using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.Services.HelpMe.Cancellation;
using Solo_Mate_backend.Services.HelpMe.Transactions;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

/// <summary>
/// Database-independent cancellation service contract.
///
/// Implementations must obtain trusted resource snapshots
/// and current authorization information from the backend.
///
/// No controller or runtime implementation is activated here.
/// </summary>
/// <remarks>
/// This service is the single cancellation mutation owner
/// for both requester cancellation and helper withdrawal.
///
/// Implementations must validate input and current actor
/// authorization, obtain trusted resource snapshots,
/// evaluate authorized idempotency replay and use the
/// approved cancellation transaction planning policies.
///
/// New mutations must preserve request and assignment
/// concurrency requirements.
///
/// Domain changes, history, idempotency results and outbox
/// events must be persisted atomically.
///
/// A planning result alone must never be represented as
/// a successfully committed runtime mutation.
/// </remarks>

public interface IHelpCancellationService
{
    Task<HelpTransactionResult<HelpCancellationDecision>>
        CancelRequestAsync(
            Guid authenticatedUserId,
            CancelHelpRequestDto request,
            CancellationToken cancellationToken);

    Task<HelpTransactionResult<HelpCancellationDecision>>
        WithdrawAssignmentAsync(
            Guid authenticatedUserId,
            WithdrawHelpAssignmentRequestDto request,
            CancellationToken cancellationToken);
}
