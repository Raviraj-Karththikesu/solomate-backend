namespace Solo_Mate_backend.Services.Authentication;

public static class AuthSecurityPolicy
{
    public const int MinimumPasswordLength = 15;

    public const int MaximumPasswordLength = 128;

    public const int PasswordHashIterations = 600_000;

    public const int PasswordSaltSize = 16;

    public const int PasswordHashSize = 32;

    public const int OtpLength = 6;

    public const int MaximumOtpFailedAttempts = 5;

    public const int MaximumOtpResends = 3;

    public const int OtpVerifierSize = 32;

    public const int MinimumOtpSecretKeySize = 32;

    public const int RandomTokenSize = 32;

    public static readonly TimeSpan OtpLifetime =
        TimeSpan.FromMinutes(5);

    public static readonly TimeSpan OtpResendCooldown =
        TimeSpan.FromSeconds(60);

    public static readonly TimeSpan AccessTokenLifetime =
        TimeSpan.FromMinutes(15);

    public static readonly TimeSpan RefreshTokenFamilyLifetime =
        TimeSpan.FromDays(7);

    public static readonly TimeSpan PasswordResetTokenLifetime =
        TimeSpan.FromMinutes(10);

    public static readonly TimeSpan JwtClockSkew =
        TimeSpan.FromSeconds(30);
}
