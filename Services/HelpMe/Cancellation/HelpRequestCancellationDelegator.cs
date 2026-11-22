using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.Interfaces.Services.HelpMe;
using Solo_Mate_backend.Services.HelpMe.Transactions;

namespace Solo_Mate_backend.Services.HelpMe.Cancellation;

/// <summary>
/// Single forwarding path for requester cancellation.
///
/// This component does not implement cancellation business
/// rules and does not perform any database writes.
///
/// The injected cancellation service remains responsible
/// for validation, authorization, idempotency, concurrency
/// and transactional persistence.
/// </summary>
public sealed class HelpRequestCancellationDelegator
{
    private readonly IHelpCancellationService
        _cancellationService;

    public HelpRequestCancellationDelegator(
        IHelpCancellationService cancellationService)
    {
        ArgumentNullException.ThrowIfNull(
            cancellationService);

        _cancellationService = cancellationService;
    }

    public Task<HelpTransactionResult<HelpCancellationDecision>>
        CancelAsync(
            Guid authenticatedUserId,
            CancelHelpRequestDto request,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        return _cancellationService.CancelRequestAsync(
            authenticatedUserId,
            request,
            cancellationToken);
    }
}
