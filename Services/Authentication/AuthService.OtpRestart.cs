using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    /// <summary>
    /// Restart policy for email OTP flows requested by email address (password recovery
    /// and verification re-requests). Runs inside the caller's transaction.
    /// <list type="bullet">
    /// <item>An unexpired, unconsumed challenge is reused (same id). A new code is sent
    /// only when its resend cooldown has passed and resends remain; otherwise nothing
    /// is sent and the caller returns the existing challenge.</item>
    /// <item>An unexpired challenge locked by failed attempts is never replaced, so the
    /// attempt limit cannot be bypassed by asking for a new code.</item>
    /// <item>Otherwise (no flow, consumed, or expired) older unconsumed challenges are
    /// superseded and a new challenge with <paramref name="newChallengeId"/> is created.</item>
    /// </list>
    /// </summary>
    private async Task<IssuedEmailChallenge?> IssueOrReuseEmailChallengeAsync(
        User user,
        string purpose,
        Guid newChallengeId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var state = await GetOtpFlowStateAsync(user.UserId, purpose, cancellationToken);
        var latest = state.Challenge;

        if (latest is not null && !latest.ConsumedAt.HasValue && latest.ExpiresAt > now)
        {
            if (state.Status == OtpFlowStatus.AttemptLimitReached)
            {
                return null;
            }

            var cooldownOver = now >= latest.SentAt.Add(AuthSecurityPolicy.OtpResendCooldown);
            if (state.Status != OtpFlowStatus.ExistingFlow || !cooldownOver)
            {
                return new IssuedEmailChallenge { Challenge = latest, OtpCode = null };
            }

            string code;
            do
            {
                code = _otpSecurity.GenerateCode();
            }
            while (_otpSecurity.VerifyCode(
                latest.ChallengeId, latest.UserId, latest.Purpose, code, latest.CodeVerifierHash));

            latest.CodeVerifierHash = _otpSecurity.GenerateCodeVerifier(
                latest.ChallengeId, latest.UserId, latest.Purpose, code);
            latest.SentAt = now;
            latest.ExpiresAt = now.Add(AuthSecurityPolicy.OtpLifetime);
            latest.ResendCount++;
            TouchUser(user, now);

            return new IssuedEmailChallenge { Challenge = latest, OtpCode = code };
        }

        foreach (var stale in await _challenges.GetUnconsumedByUserAndPurposeAsync(
                     user.UserId, purpose, cancellationToken))
        {
            stale.ConsumedAt = now;
        }

        var otpCode = _otpSecurity.GenerateCode();
        var challenge = new VerificationChallenge
        {
            ChallengeId = newChallengeId,
            UserId = user.UserId,
            Purpose = purpose,
            Channel = AuthConstants.Channels.Email,
            DestinationMasked = MaskEmail(user.Email),
            CodeVerifierHash = _otpSecurity.GenerateCodeVerifier(
                newChallengeId, user.UserId, purpose, otpCode),
            SentAt = now,
            ExpiresAt = now.Add(AuthSecurityPolicy.OtpLifetime),
            Attempts = 0,
            ResendCount = 0,
            ConsumedAt = null
        };

        await _challenges.AddAsync(challenge, cancellationToken);
        TouchUser(user, now);

        return new IssuedEmailChallenge { Challenge = challenge, OtpCode = otpCode };
    }

    // Participates in optimistic concurrency for simultaneous starts.
    private static void TouchUser(User user, DateTime now)
    {
        user.UpdatedAt = user.UpdatedAt.HasValue && user.UpdatedAt.Value >= now
            ? user.UpdatedAt.Value.AddTicks(1)
            : now;
    }

    private sealed class IssuedEmailChallenge
    {
        public required VerificationChallenge Challenge { get; init; }

        /// <summary>The code to email, or null when nothing should be sent.</summary>
        public required string? OtpCode { get; init; }
    }
}
