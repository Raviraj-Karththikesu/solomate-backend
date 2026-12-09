using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class AuthEmailService : IAuthEmailService
{
    private readonly IEmailDeliveryService _emailDeliveryService;

    private readonly AccountEmailLinks? _links;

    public AuthEmailService(
        IEmailDeliveryService emailDeliveryService, AccountEmailLinks? links = null)
    {
        _links = links;
        _emailDeliveryService = emailDeliveryService
            ?? throw new ArgumentNullException(
                nameof(emailDeliveryService));
    }

    public Task SendChallengeAsync(bool recovery, Guid challengeId, string email, string code,
        DateTime expiry, CancellationToken cancellationToken)
    {
        if (_links is null)
            return recovery ? SendPasswordRecoveryOtpAsync(email, code, expiry, cancellationToken)
                            : SendEmailVerificationOtpAsync(email, code, expiry, cancellationToken);
        var action = recovery ? "Reset your password" : "Verify your email";
        var link = _links.Create(recovery, challengeId, code, expiry);
        return _emailDeliveryService.SendAsync(new EmailDeliveryMessage
        {
            RecipientEmail = email,
            Subject = $"SoloMate - {action}",
            Body = $"{action}:\n\n{link}\n\nExpires at {expiry:u}. If you did not request this, ignore this email."
        }, cancellationToken);
    }

    public Task SendEmailVerificationOtpAsync(
        string email,
        string otpCode,
        DateTime expiresAt,
        CancellationToken cancellationToken = default)
    {
        return SendOtpAsync(
            email,
            otpCode,
            expiresAt,
            "SoloMate - Verify your email",
            "Use this code to verify your SoloMate email address.",
            cancellationToken);
    }

    public Task SendPasswordRecoveryOtpAsync(
        string email,
        string otpCode,
        DateTime expiresAt,
        CancellationToken cancellationToken = default)
    {
        return SendOtpAsync(
            email,
            otpCode,
            expiresAt,
            "SoloMate - Password recovery",
            "Use this code to recover your SoloMate account.",
            cancellationToken);
    }

    public Task SendPasswordChangedNotificationAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        var message = new EmailDeliveryMessage
        {
            RecipientEmail = email,
            Subject = "SoloMate - Password changed",
            Body =
                "Your SoloMate account password has been changed. " +
                "If you did not request this change, " +
                "please contact SoloMate support immediately."
        };

        return _emailDeliveryService.SendAsync(
            message,
            cancellationToken);
    }

    private Task SendOtpAsync(
        string email,
        string otpCode,
        DateTime expiresAt,
        string subject,
        string introduction,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        if (otpCode is null ||
            otpCode.Length != AuthSecurityPolicy.OtpLength ||
            !otpCode.All(character =>
                character >= '0' && character <= '9'))
        {
            throw new ArgumentException(
                "Invalid OTP format.",
                nameof(otpCode));
        }

        if (expiresAt.Kind != DateTimeKind.Utc ||
            expiresAt <= DateTime.UtcNow)
        {
            throw new ArgumentException(
                "A valid future UTC expiration is required.",
                nameof(expiresAt));
        }

        var message = new EmailDeliveryMessage
        {
            RecipientEmail = email,
            Subject = subject,
            Body =
                $"{introduction}\n\n" +
                $"Verification code: {otpCode}\n\n" +
                $"Expires at: {expiresAt:yyyy-MM-dd HH:mm:ss} UTC\n\n" +
                "Do not share this code with anyone. " +
                "If you did not request this code, " +
                "you can ignore this email."
        };

        return _emailDeliveryService.SendAsync(
            message,
            cancellationToken);
    }
}
