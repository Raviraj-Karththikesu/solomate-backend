namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IAuthEmailService
{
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
