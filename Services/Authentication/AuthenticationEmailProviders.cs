using System.Net;
using System.Net.Mail;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

/// <summary>
/// Optional providers for the authentication module, registered before
/// <see cref="AuthenticationApiRegistration.AddAuthenticationApiModule"/> so they
/// replace its fail-closed defaults. Nothing is registered unless configured.
///
/// <c>Authentication:Email:Smtp</c>: Host, Port, FromAddress, optional FromName,
/// EnableSsl, UserName, Password. Plain (non-TLS) SMTP is allowed only in
/// Development, for a local catcher such as Mailpit.
///
/// <c>Authentication:CompromisedPasswords:SkipInDevelopment</c>: Development-only
/// opt-in that treats passwords as not found in a breach corpus until the approved
/// data source exists (P-2). The length rules and the approved blocklist still apply.
/// </summary>
public static class AuthenticationEmailProviders
{
    public static IServiceCollection AddAuthenticationOptionalProviders(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var section = configuration.GetSection(AuthenticationApiRegistration.Section);

        var smtp = section.GetSection("Email:Smtp");
        if (!string.IsNullOrWhiteSpace(smtp["Host"]))
        {
            var options = SmtpEmailOptions.Read(smtp, environment.IsDevelopment());
            services.AddSingleton(options);
            services.AddSingleton<IEmailDeliveryService, SmtpEmailDeliveryService>();
        }

        if (section.GetValue<bool>("CompromisedPasswords:SkipInDevelopment"))
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "Skipping the compromised-password check is allowed only in Development.");
            }

            services.AddSingleton<ICompromisedPasswordChecker, DevelopmentSkippedCompromisedPasswordChecker>();
        }

        return services;
    }
}

public sealed class SmtpEmailOptions
{
    public required string Host { get; init; }
    public required int Port { get; init; }
    public required MailAddress From { get; init; }
    public required bool EnableSsl { get; init; }
    public NetworkCredential? Credentials { get; init; }

    internal static SmtpEmailOptions Read(IConfigurationSection section, bool isDevelopment)
    {
        var host = section["Host"]!.Trim();

        if (!int.TryParse(section["Port"], out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException("Authentication SMTP port is invalid.");

        MailAddress from;
        try
        {
            from = new MailAddress(section["FromAddress"] ?? string.Empty, section["FromName"] ?? "SoloMate");
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Authentication SMTP sender address is invalid.");
        }

        var enableSsl = section.GetValue<bool>("EnableSsl");
        if (!enableSsl && !isDevelopment)
            throw new InvalidOperationException("Authentication SMTP requires TLS outside Development.");

        var userName = section["UserName"];
        var password = section["Password"];
        NetworkCredential? credentials = null;
        if (!string.IsNullOrEmpty(userName) || !string.IsNullOrEmpty(password))
        {
            if (string.IsNullOrEmpty(userName) || string.IsNullOrEmpty(password))
                throw new InvalidOperationException("Authentication SMTP credentials are incomplete.");
            credentials = new NetworkCredential(userName, password);
        }

        return new SmtpEmailOptions
        {
            Host = host, Port = port, From = from, EnableSsl = enableSsl, Credentials = credentials
        };
    }
}

/// <summary>Sends plain-text authentication email over SMTP.</summary>
public sealed class SmtpEmailDeliveryService : IEmailDeliveryService
{
    private readonly SmtpEmailOptions _options;

    public SmtpEmailDeliveryService(SmtpEmailOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task SendAsync(EmailDeliveryMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();

        using var mail = new MailMessage
        {
            From = _options.From,
            Subject = message.Subject,
            Body = message.Body,
            IsBodyHtml = false
        };
        mail.To.Add(new MailAddress(message.RecipientEmail));

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = _options.Credentials,
            Timeout = 20_000
        };

        try
        {
            await client.SendMailAsync(mail, cancellationToken);
        }
        catch (Exception exception) when (exception is SmtpException or InvalidOperationException or IOException)
        {
            // Provider errors can echo addresses or server details; never surface them.
            throw AuthServiceException.OperationUnavailable();
        }
    }
}

/// <summary>
/// Development-only stand-in until an approved breach-corpus source exists (P-2).
/// Registered only when explicitly opted in and the host runs in Development.
/// </summary>
public sealed class DevelopmentSkippedCompromisedPasswordChecker : ICompromisedPasswordChecker
{
    public Task<CompromisedPasswordStatus> CheckAsync(string password, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        return Task.FromResult(CompromisedPasswordStatus.NotFound);
    }
}
