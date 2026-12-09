using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers.Authentication;

// Activated only through AuthenticationControllerFeatureProvider.
// An unmodified host never exposes these endpoints.
[NonController]
[ApiController]
[Route("api/auth")]
// No class-level [Produces]: it would overwrite the application/problem+json
// content type that AuthApiErrorMapper sets on error responses.
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService
            ?? throw new ArgumentNullException(nameof(authService));
    }

    [AllowAnonymous]
    [HttpGet("email-link/{actionName:regex(^(verify|recover)$)}")]
    public IActionResult EmailLinkPage()
    {
        Response.Headers["Cache-Control"] = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
        return Content(AccountEmailPage.Html, "text/html; charset=utf-8");
    }

    [AllowAnonymous]
    [HttpPost("email-link/{actionName:regex(^(verify|recover)$)}")]
    public async Task<IActionResult> ConfirmEmailLink(string actionName, [FromBody] string token, CancellationToken cancellationToken)
    {
        var links = HttpContext.RequestServices.GetService<AccountEmailLinks>();
        if (links is null || string.IsNullOrWhiteSpace(token) || token.Length > 4096) return BadRequest();
        VerifyOtpRequestDto challenge;
        try { challenge = links.Read(actionName, token); }
        catch (System.Security.Cryptography.CryptographicException) { return BadRequest(); }
        if (actionName == "recover")
            return await ExecuteAsync(() => _authService.VerifyPasswordRecoveryOtpAsync(challenge, cancellationToken));
        return await ExecuteAsync(() => _authService.VerifyEmailAsync(challenge, cancellationToken));
    }

    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType(typeof(OtpChallengeResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> Register(
        [FromBody] RegisterRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.RegisterAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.LoginAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("verify-email")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> VerifyEmail(
        [FromBody] VerifyOtpRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.VerifyEmailAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("resend-otp")]
    [ProducesResponseType(typeof(OtpChallengeResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> ResendOtp(
        [FromBody] ResendOtpRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.ResendOtpAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("resend-verification")]
    [ProducesResponseType(typeof(OtpChallengeResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> ResendVerification(
        [FromBody] ResendVerificationRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.ResendVerificationAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [ProducesResponseType(typeof(PasswordRecoveryChallengeResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.ForgotPasswordAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("verify-recovery-otp")]
    [ProducesResponseType(typeof(PasswordRecoveryResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> VerifyRecoveryOtp(
        [FromBody] VerifyOtpRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.VerifyPasswordRecoveryOtpAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.ResetPasswordAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public Task<IActionResult> Refresh(
        [FromBody] RefreshTokenRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.RefreshTokenAsync(request, cancellationToken));

    // External Google sign-in stays fail-closed (503) in the service
    // until the Project Lead approves the provider configuration.
    [AllowAnonymous]
    [HttpPost("google")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> GoogleSignIn(
        [FromBody] GoogleSignInRequestDto request,
        CancellationToken cancellationToken) =>
        ExecuteAsync(() => _authService.GoogleSignInAsync(request, cancellationToken));

    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
        {
            return Task.FromResult<IActionResult>(
                AuthApiErrorMapper.Map(AuthServiceException.AccessDenied(), Response));
        }

        return ExecuteAsync(() => _authService.ChangePasswordAsync(userId, request, cancellationToken));
    }

    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Logout(
        [FromBody] LogoutRequestDto request,
        CancellationToken cancellationToken)
    {
        // The service re-validates the subject and session-family claims
        // against the request context; this only rejects missing identities.
        if (!TryGetAuthenticatedUserId(out var userId))
        {
            return Task.FromResult<IActionResult>(
                AuthApiErrorMapper.Map(AuthServiceException.AccessDenied(), Response));
        }

        return ExecuteAsync(() => _authService.LogoutAsync(userId, request, cancellationToken));
    }

    private bool TryGetAuthenticatedUserId(out Guid userId)
    {
        userId = Guid.Empty;
        if (User.Identity?.IsAuthenticated != true) return false;

        var subjects = User.FindAll(AuthConstants.JwtClaims.Subject).ToArray();
        return subjects.Length == 1 &&
               Guid.TryParseExact(subjects[0].Value, "D", out userId) &&
               userId != Guid.Empty;
    }

    private async Task<IActionResult> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        try
        {
            var result = await operation();
            Response.Headers["Cache-Control"] = "no-store";
            if (result is OtpChallengeResponseDto otp)
                otp.UsesEmailLink = HttpContext.RequestServices?.GetService<AccountEmailLinks>() is not null;
            if (result is PasswordRecoveryChallengeResponseDto recovery)
                recovery.UsesEmailLink = HttpContext.RequestServices?.GetService<AccountEmailLinks>() is not null;
            return Ok(result);
        }
        catch (AuthServiceException exception)
        {
            return AuthApiErrorMapper.Map(exception, Response);
        }
    }

    private async Task<IActionResult> ExecuteAsync(Func<Task> operation)
    {
        try
        {
            await operation();
            Response.Headers["Cache-Control"] = "no-store";
            return NoContent();
        }
        catch (AuthServiceException exception)
        {
            return AuthApiErrorMapper.Map(exception, Response);
        }
    }
}
