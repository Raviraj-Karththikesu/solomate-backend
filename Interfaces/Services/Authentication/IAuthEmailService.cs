namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IAuthEmailService
{
    Task SendChallengeAsync(bool recovery, Guid challengeId, string email, string code,
        DateTime expiry, CancellationToken cancellationToken) =>
        recovery ? SendPasswordRecoveryOtpAsync(email, code, expiry, cancellationToken)
                 : SendEmailVerificationOtpAsync(email, code, expiry, cancellationToken);

    Task SendEmailVerificationOtpAsync(
        string email,
        string otpCode,
        DateTime expiresAt,
        CancellationToken cancellationToken = default);

    Task SendPasswordRecoveryOtpAsync(
        string email,
        string otpCode,
        DateTime expiresAt,
        CancellationToken cancellationToken = default);

    Task SendPasswordChangedNotificationAsync(
        string email,
        CancellationToken cancellationToken = default);
}
