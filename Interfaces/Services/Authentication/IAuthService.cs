using Solo_Mate_backend.DTOs.Authentication;

namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IAuthService
{
    Task<OtpChallengeResponseDto> RegisterAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default);

    Task<AuthResponseDto> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default);

    Task VerifyEmailAsync(
        VerifyOtpRequestDto request,
        CancellationToken cancellationToken = default);

    Task<OtpChallengeResponseDto> ResendOtpAsync(
        ResendOtpRequestDto request,
        CancellationToken cancellationToken = default);

    Task<PasswordRecoveryChallengeResponseDto> ForgotPasswordAsync(
        ForgotPasswordRequestDto request,
        CancellationToken cancellationToken = default);

    Task<PasswordRecoveryResponseDto> VerifyPasswordRecoveryOtpAsync(
        VerifyOtpRequestDto request,
        CancellationToken cancellationToken = default);

    Task ResetPasswordAsync(
        ResetPasswordRequestDto request,
        CancellationToken cancellationToken = default);

    Task<AuthResponseDto> RefreshTokenAsync(
        RefreshTokenRequestDto request,
        CancellationToken cancellationToken = default);

    Task<AuthResponseDto> GoogleSignInAsync(
        GoogleSignInRequestDto request,
        CancellationToken cancellationToken = default);

    Task LogoutAsync(
        Guid authenticatedUserId,
        LogoutRequestDto request,
        CancellationToken cancellationToken = default);
}
