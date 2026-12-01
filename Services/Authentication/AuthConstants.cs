namespace Solo_Mate_backend.Services.Authentication;

using Solo_Mate_backend.Enums;

public static class AuthConstants
{
    public static class Purposes
    {
        public const string EmailVerification =
            "EMAIL_VERIFICATION";

        public const string PasswordRecovery =
            "PASSWORD_RECOVERY";

        public const string PasswordReset =
            "PASSWORD_RESET";
    }

    public static class Channels
    {
        public const string Email = "EMAIL";
    }

    public static class Roles
    {
        public const string Traveler =
            "TRAVELER";

        public const string SystemAdministrator =
            "SYSTEM_ADMINISTRATOR";

        public const string ServiceProvider =
            "SERVICE_PROVIDER";

        private static readonly Dictionary<UserRole, string> Names = new()
        {
            [UserRole.Traveler] = Traveler,
            [UserRole.SystemAdministrator] = SystemAdministrator,
            [UserRole.ServiceProvider] = ServiceProvider
        };

        internal static string GetCanonicalRole(UserRole role) =>
            Names.TryGetValue(role, out var name) ? name : throw AuthServiceException.AccessDenied();

        internal static bool TryParse(string? name, out UserRole role)
        {
            foreach (var entry in Names)
            {
                if (entry.Value == name)
                {
                    role = entry.Key;
                    return true;
                }
            }

            role = default;
            return false;
        }
    }

    public static class Providers
    {
        public const string Google = "GOOGLE";
    }

    public static class AuditEvents
    {
        public const string Registration =
            "REGISTRATION";

        public const string EmailVerification =
            "EMAIL_VERIFICATION";

        public const string OtpResend =
            "OTP_RESEND";

        public const string Login =
            "LOGIN";

        public const string PasswordRecovery =
            "PASSWORD_RECOVERY";

        public const string PasswordRecoveryVerification =
            "PASSWORD_RECOVERY_VERIFICATION";

        public const string PasswordReset =
            "PASSWORD_RESET";

        public const string TokenRefresh =
            "TOKEN_REFRESH";

        public const string TokenReuse =
            "TOKEN_REUSE";

        public const string GoogleSignIn =
            "GOOGLE_SIGN_IN";

        public const string Logout =
            "LOGOUT";

        public const string PasswordChange =
            "PASSWORD_CHANGE";

        public const string RateLimitExceeded =
            "RATE_LIMIT_EXCEEDED";
    }

    public static class AuditResults
    {
        public const string Success = "SUCCESS";

        public const string Failed = "FAILED";

        public const string Rejected = "REJECTED";

        public const string RateLimited = "RATE_LIMITED";
    }

    public static class JwtClaims
    {
        public const string Subject = "sub";

        public const string Role = "role";

        public const string TokenId = "jti";

        // Stable across refresh-token rotations.
        public const string SessionFamilyId = "sid";
    }
}
