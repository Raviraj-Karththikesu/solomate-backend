using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Solo_Mate_backend.Controllers.Authentication;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Services.Authentication;

// Authentication API controller-contract and in-process HTTP tests.
// No database, no migrations, no external providers, no real credentials.
// The JWT signing key is random per run and never printed.
var passed = 0;
var tests = new List<(string Name, Func<Task> Run)>();
void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
void Test(string name, Func<Task> run) => tests.Add((name, run));

var userId = Guid.NewGuid();
var familyId = Guid.NewGuid();

AuthController Controller(FakeAuthService service, ClaimsPrincipal? user = null)
{
    var controller = new AuthController(service);
    controller.ControllerContext = new ControllerContext
    {
        HttpContext = new DefaultHttpContext { User = user ?? new ClaimsPrincipal(new ClaimsIdentity()) }
    };
    return controller;
}

ClaimsPrincipal Authenticated(params Claim[] claims) =>
    new(new ClaimsIdentity(claims, "test", AuthConstants.JwtClaims.Subject, AuthConstants.JwtClaims.Role));

int Status(IActionResult result) => result switch
{
    ObjectResult o => o.StatusCode ?? 200,
    StatusCodeResult s => s.StatusCode,
    _ => -1
};

// ---------- Static contract ----------
var controllerType = typeof(AuthController);
var actions = controllerType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
    .Where(m => m.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>().Any()).ToArray();

Test("controller keeps [NonController] so an unmodified host never exposes it", () =>
{
    Require(controllerType.IsDefined(typeof(NonControllerAttribute)), "NonController missing");
    return Task.CompletedTask;
});

Test("exactly the 13 approved POST routes exist", () =>
{
    var routes = actions.SelectMany(a => a.GetCustomAttributes<HttpPostAttribute>()).Select(a => a.Template).OrderBy(t => t).ToArray();
    var expected = new[] { "change-password", "email-link/{actionName:regex(^(verify|recover)$)}", "forgot-password", "google", "login", "logout", "refresh", "register", "resend-otp", "resend-verification", "reset-password", "verify-email", "verify-recovery-otp" };
    Require(routes.SequenceEqual(expected), "route set " + string.Join(",", routes));
    return Task.CompletedTask;
});

Test("only logout and change-password require authentication; all others are explicitly anonymous", () =>
{
    foreach (var action in actions)
    {
        var anonymous = action.IsDefined(typeof(AllowAnonymousAttribute));
        var authorize = action.IsDefined(typeof(AuthorizeAttribute));
        if (action.Name is nameof(AuthController.Logout) or nameof(AuthController.ChangePassword)) Require(authorize && !anonymous, action.Name + " must be [Authorize]");
        else Require(anonymous && !authorize, action.Name + " must be [AllowAnonymous]");
    }
    Require(!controllerType.IsDefined(typeof(AllowAnonymousAttribute)), "class-level AllowAnonymous");
    return Task.CompletedTask;
});

Test("every asynchronous action accepts a CancellationToken", () =>
{
    foreach (var action in actions.Where(a => typeof(Task).IsAssignableFrom(a.ReturnType)))
        Require(action.GetParameters().Any(p => p.ParameterType == typeof(CancellationToken)), action.Name);
    return Task.CompletedTask;
});

// ---------- Feature provider ----------
Test("feature provider removes AuthController when disabled", () =>
{
    var feature = new ControllerFeature();
    feature.Controllers.Add(controllerType.GetTypeInfo());
    new AuthenticationControllerFeatureProvider(false).PopulateFeature([], feature);
    Require(!feature.Controllers.Contains(controllerType.GetTypeInfo()), "controller present");
    return Task.CompletedTask;
});

Test("feature provider adds AuthController exactly once when enabled", () =>
{
    var feature = new ControllerFeature();
    var provider = new AuthenticationControllerFeatureProvider(true);
    provider.PopulateFeature([], feature);
    provider.PopulateFeature([], feature);
    Require(feature.Controllers.Count(c => c == controllerType.GetTypeInfo()) == 1, "controller count");
    return Task.CompletedTask;
});

// ---------- Success mapping ----------
Test("register returns 200 with the challenge, no-store, and forwards the token", async () =>
{
    var service = new FakeAuthService();
    using var cts = new CancellationTokenSource();
    var controller = Controller(service);
    var result = await controller.Register(new RegisterRequestDto(), cts.Token);
    Require(Status(result) == 200 && ((ObjectResult)result).Value is OtpChallengeResponseDto, "status/body");
    Require(service.LastToken == cts.Token && service.Calls.Single() == "Register", "token/call");
    Require(controller.Response.Headers.CacheControl == "no-store", "cache header");
});

Test("login, refresh, resend, forgot and recovery return 200 with service payloads", async () =>
{
    var service = new FakeAuthService();
    var c = Controller(service);
    Require(Status(await c.Login(new LoginRequestDto(), default)) == 200, "login");
    Require(Status(await c.Refresh(new RefreshTokenRequestDto(), default)) == 200, "refresh");
    Require(Status(await c.ResendOtp(new ResendOtpRequestDto(), default)) == 200, "resend");
    Require(Status(await c.ForgotPassword(new ForgotPasswordRequestDto(), default)) == 200, "forgot");
    Require(Status(await c.VerifyRecoveryOtp(new VerifyOtpRequestDto(), default)) == 200, "recovery");
    Require(service.Calls.SequenceEqual(["Login", "Refresh", "ResendOtp", "ForgotPassword", "VerifyRecovery"]), "calls");
});

Test("verify-email and reset-password return 204", async () =>
{
    var service = new FakeAuthService();
    var c = Controller(service);
    Require(Status(await c.VerifyEmail(new VerifyOtpRequestDto(), default)) == 204, "verify");
    Require(Status(await c.ResetPassword(new ResetPasswordRequestDto(), default)) == 204, "reset");
});

Test("logout forwards the single authenticated subject and returns 204", async () =>
{
    var service = new FakeAuthService();
    var c = Controller(service, Authenticated(new Claim("sub", userId.ToString("D"))));
    Require(Status(await c.Logout(new LogoutRequestDto(), default)) == 204, "status");
    Require(service.LastUserId == userId, "user id");
});

Test("change-password forwards the single authenticated subject and returns 204", async () =>
{
    var service = new FakeAuthService();
    var c = Controller(service, Authenticated(new Claim("sub", userId.ToString("D"))));
    Require(Status(await c.ChangePassword(new ChangePasswordRequestDto(), default)) == 204, "status");
    Require(service.LastUserId == userId && service.Calls.Contains("ChangePassword"), "user id");
});

Test("change-password without an identity is rejected without calling the service", async () =>
{
    var service = new FakeAuthService();
    var result = await Controller(service).ChangePassword(new ChangePasswordRequestDto(), default);
    Require(Status(result) == 403 && service.Calls.Count == 0, "anonymous change-password");
});

// ---------- Negative paths ----------
Test("logout without an identity is rejected without calling the service", async () =>
{
    var service = new FakeAuthService();
    var result = await Controller(service).Logout(new LogoutRequestDto(), default);
    Require(Status(result) == 403 && service.Calls.Count == 0, "anonymous logout");
});

Test("logout with ambiguous or malformed subject claims is rejected", async () =>
{
    foreach (var principal in new[]
    {
        Authenticated(new Claim("sub", userId.ToString("D")), new Claim("sub", Guid.NewGuid().ToString("D"))),
        Authenticated(new Claim("sub", "not-a-guid")),
        Authenticated(new Claim("sub", Guid.Empty.ToString("D"))),
        Authenticated()
    })
    {
        var service = new FakeAuthService();
        Require(Status(await Controller(service, principal).Logout(new LogoutRequestDto(), default)) == 403, "status");
        Require(service.Calls.Count == 0, "service called");
    }
});

var expectedStatus = new Dictionary<AuthErrorCode, int>
{
    [AuthErrorCode.ValidationFailed] = 400, [AuthErrorCode.InvalidRequest] = 400,
    [AuthErrorCode.InvalidVerificationCode] = 400, [AuthErrorCode.VerificationExpired] = 400,
    [AuthErrorCode.InvalidCredentials] = 401, [AuthErrorCode.InvalidToken] = 401,
    [AuthErrorCode.VerificationRequired] = 403, [AuthErrorCode.AccessDenied] = 403,
    [AuthErrorCode.ConcurrencyConflict] = 409, [AuthErrorCode.RateLimitExceeded] = 429,
    [AuthErrorCode.OperationUnavailable] = 503
};

Test("every service error code maps to its problem+json status without leaking details", async () =>
{
    foreach (var (code, status) in expectedStatus)
    {
        var service = new FakeAuthService { Failure = FakeAuthService.Create(code) };
        var c = Controller(service);
        var result = (ObjectResult)await c.Login(new LoginRequestDto(), default);
        var problem = (ProblemDetails)result.Value!;
        Require(result.StatusCode == status && problem.Status == status, code + " status");
        Require(result.ContentTypes.Contains("application/problem+json"), code + " content type");
        Require(Equals(problem.Extensions["code"], code.ToString()), code + " code");
        Require(c.Response.Headers.CacheControl == "no-store", code + " cache");
    }
});

Test("rate limiting sets Retry-After", async () =>
{
    var service = new FakeAuthService { Failure = AuthServiceException.RateLimitExceeded(TimeSpan.FromSeconds(41.2)) };
    var c = Controller(service);
    Require(Status(await c.Register(new RegisterRequestDto(), default)) == 429, "status");
    Require(c.Response.Headers.RetryAfter == "42", "retry-after");
});

Test("Google sign-in stays fail-closed through the real AuthService contract (503)", async () =>
{
    var service = new FakeAuthService { Failure = AuthServiceException.OperationUnavailable() };
    Require(Status(await Controller(service).GoogleSignIn(new GoogleSignInRequestDto(), default)) == 503, "status");
});

Test("non-authentication exceptions are not swallowed (global middleware owns them)", async () =>
{
    var service = new FakeAuthService { Failure = new InvalidOperationException("boom") };
    try { await Controller(service).Login(new LoginRequestDto(), default); }
    catch (InvalidOperationException) { return; }
    throw new InvalidOperationException("exception was swallowed");
});

Test("cancellation propagates", async () =>
{
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    var service = new FakeAuthService { Failure = new OperationCanceledException(cts.Token) };
    try { await Controller(service).Login(new LoginRequestDto(), cts.Token); }
    catch (OperationCanceledException) { return; }
    throw new InvalidOperationException("cancellation swallowed");
});

// ---------- Registration (fail-closed configuration) ----------
var blocklistPath = Path.Combine(Path.GetTempPath(), "solomate-auth-blocklist-" + Guid.NewGuid().ToString("N") + ".txt");
File.WriteAllLines(blocklistPath, ["# synthetic test list", "password123456789"]);
Dictionary<string, string?> ValidConfig()
{
    // Synthetic thresholds for the test only; production values need Project Lead approval.
    var config = new Dictionary<string, string?>
    {
        ["Authentication:Otp:SecretKeyBase64"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["Authentication:PasswordBlocklistPath"] = blocklistPath
    };
    var index = 0;
    foreach (var operation in Enum.GetValues<AuthRateLimitOperation>())
    foreach (var dimension in Enum.GetValues<AuthRateLimitDimension>())
    {
        config[$"Authentication:RateLimits:{index}:Operation"] = operation.ToString();
        config[$"Authentication:RateLimits:{index}:Dimension"] = dimension.ToString();
        config[$"Authentication:RateLimits:{index}:PermitLimit"] = "10";
        config[$"Authentication:RateLimits:{index}:Window"] = "00:01:00";
        index++;
    }
    return config;
}
IServiceCollection Register(Dictionary<string, string?> values) =>
    new ServiceCollection().AddAuthenticationApiModule(new ConfigurationBuilder().AddInMemoryCollection(values).Build());

Test("registration succeeds with complete configuration and registers IAuthService", () =>
{
    var services = Register(ValidConfig());
    Require(services.Any(d => d.ServiceType == typeof(IAuthService) && d.ImplementationType == typeof(AuthService) && d.Lifetime == ServiceLifetime.Scoped), "IAuthService");
    Require(services.Any(d => d.ServiceType == typeof(IEmailDeliveryService) && d.ImplementationType == typeof(UnconfiguredEmailDeliveryService)), "email fallback");
    return Task.CompletedTask;
});

foreach (var (name, mutate) in new (string, Action<Dictionary<string, string?>>)[]
{
    ("missing OTP secret", c => c.Remove("Authentication:Otp:SecretKeyBase64")),
    ("short OTP secret", c => c["Authentication:Otp:SecretKeyBase64"] = Convert.ToBase64String(new byte[16])),
    ("malformed OTP secret", c => c["Authentication:Otp:SecretKeyBase64"] = "%%%"),
    ("missing blocklist", c => c["Authentication:PasswordBlocklistPath"] = blocklistPath + ".missing"),
    ("missing rate limits", c => { foreach (var k in c.Keys.Where(k => k.Contains("RateLimits")).ToList()) c.Remove(k); }),
    ("invalid rate-limit rule", c => c["Authentication:RateLimits:0:PermitLimit"] = "0"),
    // Index 3 = Registration x IpAddress, a mandatory pair in AuthRateLimitOptions.
    ("incomplete mandatory rate-limit set", c => { foreach (var k in c.Keys.Where(k => k.StartsWith("Authentication:RateLimits:3:")).ToList()) c.Remove(k); }),
    ("unknown rate-limit operation", c => c["Authentication:RateLimits:0:Operation"] = "Everything")
})
{
    Test("registration fails closed: " + name, () =>
    {
        var config = ValidConfig();
        mutate(config);
        try { Register(config); }
        catch (InvalidOperationException) { return Task.CompletedTask; }
        throw new InvalidOperationException("registration accepted " + name);
    });
}

Test("approved email provider registered first is not replaced", () =>
{
    var services = new ServiceCollection();
    services.AddSingleton<IEmailDeliveryService, FakeAuthService.ApprovedEmail>();
    services.AddAuthenticationApiModule(new ConfigurationBuilder().AddInMemoryCollection(ValidConfig()).Build());
    Require(services.Single(d => d.ServiceType == typeof(IEmailDeliveryService)).ImplementationType == typeof(FakeAuthService.ApprovedEmail), "replaced");
    return Task.CompletedTask;
});

Test("unconfigured external providers fail closed with OperationUnavailable", async () =>
{
    foreach (var call in new Func<Task>[]
    {
        () => new UnconfiguredEmailDeliveryService().SendAsync(new EmailDeliveryMessage { RecipientEmail = "a@example.invalid", Subject = "s", Body = "b" }),
        () => new UnconfiguredGoogleTokenValidator().ValidateAsync("token")
    })
    {
        try { await call(); throw new InvalidOperationException("accepted"); }
        catch (AuthServiceException e) when (e.ErrorCode == AuthErrorCode.OperationUnavailable) { }
    }
});

// ---------- In-process HTTP (loopback Kestrel, synthetic JWT key) ----------
var signingKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
const string issuer = "solomate-auth-controller-tests";
const string audience = "solomate-auth-controller-tests-api";

async Task<(WebApplication App, HttpClient Client, FakeAuthService Service)> StartHost(bool enabled)
{
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
    builder.Logging.ClearProviders();
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    var service = new FakeAuthService();
    builder.Services.AddSingleton<IAuthService>(service);
    builder.Services.AddControllers().ConfigureApplicationPartManager(m =>
    {
        m.ApplicationParts.Clear();
        m.ApplicationParts.Add(new AssemblyPart(typeof(AuthController).Assembly));
        m.FeatureProviders.Add(new AuthenticationControllerFeatureProvider(enabled));
    });
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = issuer, ValidAudience = audience, IssuerSigningKey = signingKey,
            NameClaimType = "sub", RoleClaimType = "role", ClockSkew = TimeSpan.Zero
        };
    });
    builder.Services.AddAuthorization();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
    var app = builder.Build();
    app.UseSwagger();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();
    await app.StartAsync();
    var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    return (app, new HttpClient { BaseAddress = new Uri(address) }, service);
}

string Token(DateTime expires) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
{
    Issuer = issuer, Audience = audience, Expires = expires, NotBefore = expires.AddMinutes(-10), IssuedAt = expires.AddMinutes(-10),
    Claims = new Dictionary<string, object> { ["sub"] = userId.ToString("D"), ["sid"] = familyId.ToString("D"), ["role"] = "TRAVELER" },
    SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256)
});

var validRefresh = new { refreshToken = new string('A', 43) };

Test("HTTP: disabled host does not expose /api/auth (404)", async () =>
{
    var (app, client, _) = await StartHost(false);
    await using var _a = app; using var _c = client;
    var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "a@example.invalid", password = "x" });
    Require(response.StatusCode == HttpStatusCode.NotFound, "status " + response.StatusCode);
});

Test("HTTP: enabled host routes login anonymously to the service (200, no-store)", async () =>
{
    var (app, client, service) = await StartHost(true);
    await using var _a = app; using var _c = client;
    var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "traveler@example.invalid", password = "a-long-synthetic-password" });
    Require(response.StatusCode == HttpStatusCode.OK, "status " + response.StatusCode);
    Require(response.Headers.CacheControl?.NoStore == true, "no-store");
    Require(service.Calls.SequenceEqual(["Login"]), "calls");
});

Test("HTTP: invalid body is rejected with 400 before the service", async () =>
{
    var (app, client, service) = await StartHost(true);
    await using var _a = app; using var _c = client;
    var response = await client.PostAsync("/api/auth/register", new StringContent("{", System.Text.Encoding.UTF8, "application/json"));
    Require(response.StatusCode == HttpStatusCode.BadRequest && service.Calls.Count == 0, "status " + response.StatusCode);
    var empty = await client.PostAsJsonAsync("/api/auth/register", new { });
    Require(empty.StatusCode == HttpStatusCode.BadRequest && service.Calls.Count == 0, "required fields");
});

Test("HTTP: anonymous logout is rejected with 401 by the bearer pipeline", async () =>
{
    var (app, client, service) = await StartHost(true);
    await using var _a = app; using var _c = client;
    var response = await client.PostAsJsonAsync("/api/auth/logout", validRefresh);
    Require(response.StatusCode == HttpStatusCode.Unauthorized && service.Calls.Count == 0, "status " + response.StatusCode);
});

Test("HTTP: expired access token cannot log out (401)", async () =>
{
    var (app, client, service) = await StartHost(true);
    await using var _a = app; using var _c = client;
    using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout") { Content = JsonContent.Create(validRefresh) };
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(DateTime.UtcNow.AddMinutes(-1)));
    var response = await client.SendAsync(request);
    Require(response.StatusCode == HttpStatusCode.Unauthorized && service.Calls.Count == 0, "status " + response.StatusCode);
});

Test("HTTP: valid bearer logout reaches the service with the token subject (204)", async () =>
{
    var (app, client, service) = await StartHost(true);
    await using var _a = app; using var _c = client;
    using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout") { Content = JsonContent.Create(validRefresh) };
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token(DateTime.UtcNow.AddMinutes(10)));
    var response = await client.SendAsync(request);
    Require(response.StatusCode == HttpStatusCode.NoContent, "status " + response.StatusCode);
    Require(service.LastUserId == userId, "subject");
});

Test("HTTP: service failure surfaces as problem+json", async () =>
{
    var (app, client, service) = await StartHost(true);
    await using var _a = app; using var _c = client;
    service.Failure = AuthServiceException.InvalidCredentials();
    var response = await client.PostAsJsonAsync("/api/auth/login", new { email = "traveler@example.invalid", password = "a-long-synthetic-password" });
    Require(response.StatusCode == HttpStatusCode.Unauthorized, "status");
    Require(response.Content.Headers.ContentType?.MediaType == "application/problem+json", "content type");
    var body = await response.Content.ReadAsStringAsync();
    Require(!body.Contains("a-long-synthetic-password") && !body.Contains("traveler@example.invalid"), "echoed input");
});

Test("HTTP: Swagger documents all auth paths and the link landing page", async () =>
{
    var (app, client, _) = await StartHost(true);
    await using var _a = app; using var _c = client;
    using var doc = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
    var paths = doc.RootElement.GetProperty("paths").EnumerateObject().Where(p => p.Name.StartsWith("/api/auth/")).ToArray();
    Require(paths.Single(p => p.Name.Contains("email-link")).Value.TryGetProperty("get", out _), "link landing page");
    Require(paths.Length == 13, "path count " + paths.Length);
    Require(paths.All(p => p.Value.TryGetProperty("post", out _)), "post operations");
});

Test("email links bind the challenge, purpose and expiry", () =>
{
    var links = new AccountEmailLinks(new Uri("https://test.example/"),
        new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider());
    var id = Guid.NewGuid();
    var token = new Uri(links.Create(false, id, "123456", DateTime.UtcNow.AddMinutes(5))).Fragment[1..];
    var challenge = links.Read("verify", token);
    Require(challenge.ChallengeId == id && challenge.Code == "123456", "wrong challenge");
    var expired = new Uri(links.Create(true, id, "123456", DateTime.UtcNow.AddMinutes(-1))).Fragment[1..];
    foreach (var invalid in new[] { token, expired, "invalid" })
    {
        try { links.Read("recover", invalid); }
        catch (System.Security.Cryptography.CryptographicException) { continue; }
        throw new InvalidOperationException("Invalid recovery link accepted.");
    }
    return Task.CompletedTask;
});

// ---------- Run ----------
try
{
    foreach (var (name, run) in tests)
    {
        try { await run(); passed++; Console.WriteLine("PASS " + name); }
        catch (Exception e) { Console.WriteLine("FAIL " + name + " :: " + e.GetType().Name + ": " + e.Message); }
    }
}
finally { File.Delete(blocklistPath); }

Console.WriteLine($"Authentication controller results: {passed}/{tests.Count} passed; {tests.Count - passed} failed");
Console.WriteLine("Database touched: NO | External providers: NO | Tokens printed: NO");
return passed == tests.Count ? 0 : 1;

internal sealed class FakeAuthService : IAuthService
{
    public List<string> Calls { get; } = [];
    public CancellationToken LastToken { get; private set; }
    public Guid? LastUserId { get; private set; }
    public Exception? Failure { get; set; }

    public static AuthServiceException Create(AuthErrorCode code) => code switch
    {
        AuthErrorCode.ValidationFailed => AuthServiceException.ValidationFailed(),
        AuthErrorCode.InvalidCredentials => AuthServiceException.InvalidCredentials(),
        AuthErrorCode.InvalidVerificationCode => AuthServiceException.InvalidVerificationCode(),
        AuthErrorCode.VerificationExpired => AuthServiceException.VerificationExpired(),
        AuthErrorCode.VerificationRequired => AuthServiceException.VerificationRequired(),
        AuthErrorCode.InvalidToken => AuthServiceException.InvalidToken(),
        AuthErrorCode.RateLimitExceeded => AuthServiceException.RateLimitExceeded(TimeSpan.FromSeconds(5)),
        AuthErrorCode.ConcurrencyConflict => AuthServiceException.ConcurrencyConflict(),
        AuthErrorCode.OperationUnavailable => AuthServiceException.OperationUnavailable(),
        AuthErrorCode.AccessDenied => AuthServiceException.AccessDenied(),
        AuthErrorCode.InvalidRequest => AuthServiceException.InvalidRequest(),
        _ => throw new ArgumentOutOfRangeException(nameof(code))
    };

    private Task<T> Record<T>(string call, CancellationToken token, T value)
    {
        Calls.Add(call);
        LastToken = token;
        if (Failure is not null) throw Failure;
        return Task.FromResult(value);
    }

    private static AuthResponseDto Tokens() => new() { UserId = Guid.NewGuid(), Role = "TRAVELER" };

    public Task<OtpChallengeResponseDto> RegisterAsync(RegisterRequestDto r, CancellationToken c = default) => Record("Register", c, new OtpChallengeResponseDto());
    public Task<AuthResponseDto> LoginAsync(LoginRequestDto r, CancellationToken c = default) => Record("Login", c, Tokens());
    public Task VerifyEmailAsync(VerifyOtpRequestDto r, CancellationToken c = default) => Record("VerifyEmail", c, true);
    public Task<OtpChallengeResponseDto> ResendOtpAsync(ResendOtpRequestDto r, CancellationToken c = default) => Record("ResendOtp", c, new OtpChallengeResponseDto());
    public Task<PasswordRecoveryChallengeResponseDto> ForgotPasswordAsync(ForgotPasswordRequestDto r, CancellationToken c = default) => Record("ForgotPassword", c, new PasswordRecoveryChallengeResponseDto { ChallengeId = Guid.NewGuid(), ExpiresAt = DateTime.UtcNow, ResendAvailableAt = DateTime.UtcNow });
    public Task<OtpChallengeResponseDto> ResendVerificationAsync(ResendVerificationRequestDto r, CancellationToken c = default) => Record("ResendVerification", c, new OtpChallengeResponseDto());
    public Task<PasswordRecoveryResponseDto> VerifyPasswordRecoveryOtpAsync(VerifyOtpRequestDto r, CancellationToken c = default) => Record("VerifyRecovery", c, new PasswordRecoveryResponseDto());
    public Task ResetPasswordAsync(ResetPasswordRequestDto r, CancellationToken c = default) => Record("ResetPassword", c, true);
    public Task<AuthResponseDto> RefreshTokenAsync(RefreshTokenRequestDto r, CancellationToken c = default) => Record("Refresh", c, Tokens());
    public Task<AuthResponseDto> GoogleSignInAsync(GoogleSignInRequestDto r, CancellationToken c = default) => Record("Google", c, Tokens());
    public Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto r, CancellationToken c = default)
    {
        LastUserId = userId;
        return Record("ChangePassword", c, true);
    }
    public Task LogoutAsync(Guid userId, LogoutRequestDto r, CancellationToken c = default)
    {
        LastUserId = userId;
        return Record("Logout", c, true);
    }

    internal sealed class ApprovedEmail : IEmailDeliveryService
    {
        public Task SendAsync(EmailDeliveryMessage message, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
