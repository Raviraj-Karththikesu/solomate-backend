using System.Net;
using System.Net.Mail;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

/// <summary>
/// Optional providers for the authentication module, registered before
/// <see cref="AuthenticationApiRegistration.AddAuthenticationApiModule"/> so they
/// replace its fail-closed defaults. Nothing is registered unless configured.
///
/// <c>Authentication:Email:Resend</c>: ApiKey, FromAddress, optional FromName.
/// Sends through the Resend HTTPS API (https://resend.com). The key must come from
/// untracked configuration (environment or user secrets), never appsettings.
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

        var resend = section.GetSection("Email:Resend");
        var smtp = section.GetSection("Email:Smtp");
        var resendConfigured = !string.IsNullOrWhiteSpace(resend["ApiKey"]);
        if (resendConfigured && !string.IsNullOrWhiteSpace(smtp["Host"]))
        {
            throw new InvalidOperationException(
                "Configure either Authentication:Email:Resend or Authentication:Email:Smtp, not both.");
        }

        if (resendConfigured)
        {
            services.AddSingleton(ResendEmailOptions.Read(resend));
            services.AddHttpClient<IEmailDeliveryService, ResendEmailDeliveryService>(client =>
            {
                client.BaseAddress = ResendEmailDeliveryService.ApiBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(20);
            });
        }
        else if (!string.IsNullOrWhiteSpace(smtp["Host"]))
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

    private readonly ILogger<SmtpEmailDeliveryService> _logger;

    public SmtpEmailDeliveryService(SmtpEmailOptions options, ILogger<SmtpEmailDeliveryService> logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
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
            // Provider messages can echo addresses or server details; log only the SMTP status
            // (e.g. MustIssueStartTlsFirst, ClientNotPermitted, or a 535 authentication failure).
            _logger.LogWarning("SMTP email delivery failed: {Type} {Status}.",
                exception.GetType().Name,
                (exception as SmtpException)?.StatusCode.ToString() ?? "-");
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

public sealed class ResendEmailOptions
{
    public required string ApiKey { get; init; }
    public required string From { get; init; }

    internal static ResendEmailOptions Read(IConfigurationSection section)
    {
        var apiKey = section["ApiKey"]!.Trim();
        if (!apiKey.StartsWith("re_", StringComparison.Ordinal) || apiKey.Length < 20 ||
            apiKey.Any(char.IsWhiteSpace))
        {
            throw new InvalidOperationException("Authentication Resend API key is invalid.");
        }

        MailAddress from;
        try
        {
            from = new MailAddress(section["FromAddress"] ?? string.Empty);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Authentication Resend sender address is invalid.");
        }

        var name = section["FromName"];
        if (name is not null && (name.Contains('<') || name.Contains('>') || name.Contains('"')))
        {
            throw new InvalidOperationException("Authentication Resend sender name is invalid.");
        }

        return new ResendEmailOptions
        {
            ApiKey = apiKey,
            From = string.IsNullOrWhiteSpace(name) ? from.Address : $"{name.Trim()} <{from.Address}>"
        };
    }
}

/// <summary>
/// Sends plain-text authentication email through the Resend HTTPS API
/// (<c>POST https://api.resend.com/emails</c>).
/// </summary>
public sealed class ResendEmailDeliveryService : IEmailDeliveryService
{
    public static readonly Uri ApiBaseAddress = new("https://api.resend.com/");

    private readonly HttpClient _http;
    private readonly ResendEmailOptions _options;
    private readonly ILogger<ResendEmailDeliveryService> _logger;

    public ResendEmailDeliveryService(
        HttpClient http,
        ResendEmailOptions options,
        ILogger<ResendEmailDeliveryService> logger)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task SendAsync(EmailDeliveryMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();

        using var request = new HttpRequestMessage(HttpMethod.Post, "emails")
        {
            Content = System.Net.Http.Json.JsonContent.Create(new
            {
                from = _options.From,
                to = new[] { message.RecipientEmail },
                subject = message.Subject,
                text = message.Body
            })
        };
        request.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _options.ApiKey);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException
                                              && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Resend email delivery failed: {Reason}", exception.GetType().Name);
            throw AuthServiceException.OperationUnavailable();
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                // Status only: the body can echo addresses. 403 without a verified domain usually
                // means the recipient is not the Resend account owner's address.
                _logger.LogWarning("Resend email delivery was rejected with HTTP {Status}.",
                    (int)response.StatusCode);
                throw AuthServiceException.OperationUnavailable();
            }
        }
    }
}
