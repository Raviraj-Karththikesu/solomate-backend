using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public enum AuthRateLimitDimension
{
    Account = 1,
    Destination = 2,
    SessionFamily = 3,
    IpAddress = 4
}

public sealed class AuthRateLimitRule
{
    public required AuthRateLimitOperation Operation
        { get; init; }

    public required AuthRateLimitDimension Dimension
        { get; init; }

    public required int PermitLimit
        { get; init; }

    public required TimeSpan Window
        { get; init; }
}

public sealed class AuthRateLimitOptions
{
    public IReadOnlyList<AuthRateLimitRule> Rules
        { get; init; } = Array.Empty<AuthRateLimitRule>();

    public void Validate()
    {
        if (Rules is null || Rules.Count == 0)
        {
            throw new InvalidOperationException(
                "Approved authentication rate-limit rules are required.");
        }

        var registeredRules =
            new HashSet<(
                AuthRateLimitOperation,
                AuthRateLimitDimension)>();

        foreach (var rule in Rules)
        {
            if (rule is null)
            {
                throw new InvalidOperationException(
                    "Rate-limit rule cannot be null.");
            }

            if (!Enum.IsDefined(rule.Operation))
            {
                throw new InvalidOperationException(
                    "Invalid authentication operation.");
            }

            if (!Enum.IsDefined(rule.Dimension))
            {
                throw new InvalidOperationException(
                    "Invalid rate-limit dimension.");
            }

            if (rule.PermitLimit <= 0)
            {
                throw new InvalidOperationException(
                    "Permit limit must be greater than zero.");
            }

            if (rule.Window <= TimeSpan.Zero)
            {
                throw new InvalidOperationException(
                    "Rate-limit window must be greater than zero.");
            }

            if (!registeredRules.Add(
                    (rule.Operation, rule.Dimension)))
            {
                throw new InvalidOperationException(
                    "Duplicate authentication rate-limit rule.");
            }
        }

        foreach (var operation in
                 Enum.GetValues<AuthRateLimitOperation>())
        {
            foreach (var dimension in
                     GetRequiredDimensions(operation))
            {
                if (!registeredRules.Contains(
                        (operation, dimension)))
                {
                    throw new InvalidOperationException(
                        $"Mandatory rate-limit rule missing for {operation}: {dimension}.");
                }
            }
        }
    }

    private static AuthRateLimitDimension[]
        GetRequiredDimensions(
            AuthRateLimitOperation operation)
    {
        return operation switch
        {
            AuthRateLimitOperation.Registration =>
                new[]
                {
                    AuthRateLimitDimension.IpAddress,
                    AuthRateLimitDimension.Destination
                },

            AuthRateLimitOperation.Login or
            AuthRateLimitOperation.VerifyEmailOtp or
            AuthRateLimitOperation.ResendOtp or
            AuthRateLimitOperation.ForgotPassword or
            AuthRateLimitOperation.VerifyRecoveryOtp or
            AuthRateLimitOperation.ResetPassword =>
                new[]
                {
                    AuthRateLimitDimension.IpAddress,
                    AuthRateLimitDimension.Account,
                    AuthRateLimitDimension.Destination
                },

            AuthRateLimitOperation.RefreshToken or
            AuthRateLimitOperation.Logout =>
                new[]
                {
                    AuthRateLimitDimension.IpAddress,
                    AuthRateLimitDimension.Account,
                    AuthRateLimitDimension.SessionFamily
                },

            AuthRateLimitOperation.GoogleSignIn =>
                new[]
                {
                    AuthRateLimitDimension.IpAddress
                },

            _ => throw new ArgumentOutOfRangeException(
                nameof(operation))
        };
    }

}
