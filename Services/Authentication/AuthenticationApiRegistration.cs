using Microsoft.Extensions.DependencyInjection.Extensions;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

/// <summary>
/// Registers the public authentication API use cases on top of
/// <see cref="AuthenticationServiceRegistration.AddJwtSecurityFoundation"/>.
///
/// Fail-closed: every security value (OTP key, password blocklist,
/// rate-limit rules) must come from approved, untracked configuration.
/// No defaults are invented here. Email delivery and compromised-password
/// lookups stay unavailable until approved providers are registered.
/// </summary>
public static class AuthenticationApiRegistration
{
    public const string Section = "Authentication";

    public static IServiceCollection AddAuthenticationApiModule(
        this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(Section);

        if (section["Email:PublicOrigin"] is { Length: > 0 } address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var origin) ||
                origin.Scheme != Uri.UriSchemeHttps || origin.PathAndQuery != "/" ||
                origin.UserInfo.Length != 0 || origin.Fragment.Length != 0)
                throw new InvalidOperationException("Email PublicOrigin must be an HTTPS origin.");
            services.AddDataProtection();
            services.AddSingleton(sp => new AccountEmailLinks(origin,
                sp.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>()));
        }

        var otpKey = ReadOtpKey(section["Otp:SecretKeyBase64"]);
        var blocklist = ReadBlocklist(section["PasswordBlocklistPath"]);
        var rateLimits = ReadRateLimits(section.GetSection("RateLimits"));

        services.AddSingleton<IOtpSecurityService>(
            new OtpSecurityService(otpKey, AuthSecurityPolicy.OtpLength));
        services.AddSingleton<ICommonPasswordChecker>(new CommonPasswordChecker(blocklist));
        services.TryAddSingleton<ICompromisedPasswordChecker, CompromisedPasswordChecker>();
        services.TryAddScoped<IPasswordPolicyService, PasswordPolicyService>();

        // Approved delivery/identity providers must be registered before this call
        // to replace the fail-closed defaults.
        services.TryAddSingleton<IEmailDeliveryService, UnconfiguredEmailDeliveryService>();
        // Google sign-in activates only when OAuth client IDs are configured
        // (Authentication:Google:ClientIds:0, :1, ...); otherwise it stays fail-closed.
        var googleClientIds = section.GetSection("Google:ClientIds").Get<string[]>()
            ?.Where(id => !string.IsNullOrWhiteSpace(id)).ToArray() ?? [];
        if (googleClientIds.Length > 0)
        {
            services.TryAddSingleton<IGoogleTokenValidator>(
                _ => new GoogleIdTokenValidator(googleClientIds));
        }
        services.TryAddSingleton<IGoogleTokenValidator, UnconfiguredGoogleTokenValidator>();
        services.TryAddScoped<IAuthEmailService, AuthEmailService>();

        services.AddSingleton(rateLimits);
        services.TryAddSingleton<IAuthRateLimiter, AuthRateLimiter>();

        services.TryAddScoped<IAuthService, AuthService>();
        return services;
    }

    private static byte[] ReadOtpKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("Authentication OTP secret is not configured.");

        byte[] key;
        try { key = Convert.FromBase64String(value); }
        catch (FormatException)
        {
            throw new InvalidOperationException("Authentication OTP secret is invalid.");
        }

        if (key.Length < 32)
            throw new InvalidOperationException("Authentication OTP secret is too short.");
        return key;
    }

    private static string[] ReadBlocklist(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new InvalidOperationException("Approved password blocklist is not configured.");

        var entries = File.ReadLines(path)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToArray();

        if (entries.Length == 0)
            throw new InvalidOperationException("Approved password blocklist is empty.");
        return entries;
    }

    private static AuthRateLimitOptions ReadRateLimits(IConfigurationSection section)
    {
        var rules = new List<AuthRateLimitRule>();
        foreach (var child in section.GetChildren())
        {
            if (!Enum.TryParse<AuthRateLimitOperation>(child["Operation"], false, out var operation) ||
                !Enum.TryParse<AuthRateLimitDimension>(child["Dimension"], false, out var dimension) ||
                !int.TryParse(child["PermitLimit"], out var permitLimit) ||
                !TimeSpan.TryParse(child["Window"], System.Globalization.CultureInfo.InvariantCulture, out var window))
            {
                throw new InvalidOperationException("Authentication rate-limit rule is invalid.");
            }

            rules.Add(new AuthRateLimitRule
            {
                Operation = operation, Dimension = dimension, PermitLimit = permitLimit, Window = window
            });
        }

        var options = new AuthRateLimitOptions { Rules = rules };
        options.Validate();
        return options;
    }
}

/// <summary>Fail-closed placeholder until an approved email provider exists.</summary>
public sealed class UnconfiguredEmailDeliveryService : IEmailDeliveryService
{
    public Task SendAsync(EmailDeliveryMessage message, CancellationToken cancellationToken = default) =>
        throw AuthServiceException.OperationUnavailable();
}

/// <summary>Fail-closed placeholder until Google sign-in is approved.</summary>
public sealed class UnconfiguredGoogleTokenValidator : IGoogleTokenValidator
{
    public Task<GoogleIdentityResult?> ValidateAsync(string idToken, CancellationToken cancellationToken = default) =>
        throw AuthServiceException.OperationUnavailable();
}
