using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.Authentication;

namespace Solo_Mate_backend.Controllers.Authentication;

[NonController]
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController : ControllerBase
{
    [HttpPost("register")]
    public IActionResult Register(
        [FromBody] RegisterRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    [HttpPost("login")]
    public IActionResult Login(
        [FromBody] LoginRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    [HttpPost("verify-email")]
    public IActionResult VerifyEmail(
        [FromBody] VerifyOtpRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    [HttpPost("resend-otp")]
    public IActionResult ResendOtp(
        [FromBody] ResendOtpRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    [HttpPost("forgot-password")]
    public IActionResult ForgotPassword(
        [FromBody] ForgotPasswordRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    [HttpPost("verify-recovery-otp")]
    public IActionResult VerifyRecoveryOtp(
        [FromBody] VerifyOtpRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    [HttpPost("reset-password")]
    public IActionResult ResetPassword(
        [FromBody] ResetPasswordRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    [HttpPost("refresh")]
    public IActionResult Refresh(
        [FromBody] RefreshTokenRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    [HttpPost("google")]
    public IActionResult GoogleSignIn(
        [FromBody] GoogleSignInRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    [HttpPost("logout")]
    public IActionResult Logout(
        [FromBody] LogoutRequestDto request)
    {
        return AuthenticationUnavailable();
    }

    private IActionResult AuthenticationUnavailable()
    {
        return StatusCode(
            503,
            new ProblemDetails
            {
                Status = 503,
                Title = "Authentication unavailable",
                Detail =
                    "This operation is temporarily unavailable."
            });
    }
}
