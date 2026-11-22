using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<OtpFlowState> GetOtpFlowStateAsync(
        Guid userId,
        string purpose,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty)
        {
            throw AuthServiceException.InvalidRequest();
        }

        if (purpose !=
                AuthConstants.Purposes.EmailVerification &&
            purpose !=
                AuthConstants.Purposes.PasswordRecovery)
        {
            throw AuthServiceException.InvalidRequest();
        }

        var challenge =
            await _challenges.GetLatestByUserAndPurposeAsync(
                userId,
                purpose,
                cancellationToken);

        if (challenge is null)
        {
            return new OtpFlowState
            {
                Status = OtpFlowStatus.NewFlow
            };
        }

        if (challenge.Attempts >=
            AuthSecurityPolicy.MaximumOtpFailedAttempts)
        {
            return new OtpFlowState
            {
                Status = OtpFlowStatus.AttemptLimitReached,
                Challenge = challenge
            };
        }

        if (challenge.ConsumedAt.HasValue)
        {
            return new OtpFlowState
            {
                Status = OtpFlowStatus.Consumed,
                Challenge = challenge
            };
        }

        if (challenge.ResendCount >=
            AuthSecurityPolicy.MaximumOtpResends)
        {
            return new OtpFlowState
            {
                Status = OtpFlowStatus.ResendLimitReached,
                Challenge = challenge
            };
        }

        return new OtpFlowState
        {
            Status = OtpFlowStatus.ExistingFlow,
            Challenge = challenge
        };
    }

    private static void EnsureNewOtpFlowAllowed(
        OtpFlowState flowState)
    {
        ArgumentNullException.ThrowIfNull(flowState);

        if (flowState.Status != OtpFlowStatus.NewFlow)
        {
            throw AuthServiceException.InvalidRequest();
        }
    }

    private enum OtpFlowStatus
    {
        NewFlow = 1,
        ExistingFlow = 2,
        AttemptLimitReached = 3,
        ResendLimitReached = 4,
        Consumed = 5
    }

    private sealed class OtpFlowState
    {
        public required OtpFlowStatus Status
            { get; init; }

        public VerificationChallenge? Challenge
            { get; init; }
    }
}
