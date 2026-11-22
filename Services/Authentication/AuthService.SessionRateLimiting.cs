using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task EnforceRefreshRateLimitAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken)
    {
        var ipAddressKey =
            _requestContext.GetRequiredIpAddressKey();

        var session =
            await _sessions.GetReadOnlyByTokenHashAsync(
                tokenHash,
                cancellationToken);

        await EnforceRateLimitAsync(
            new AuthRateLimitRequest
            {
                Operation =
                    AuthRateLimitOperation.RefreshToken,

                UserId = session?.UserId,

                SessionFamilyId =
                    session?.TokenFamilyId,

                IpAddressKey = ipAddressKey
            },
            cancellationToken);
    }

    private async Task EnforceLogoutRateLimitAsync(
        Guid authenticatedUserId,
        Guid authenticatedSessionFamilyId,
        CancellationToken cancellationToken)
    {
        var trustedUserId =
            _requestContext.GetAuthenticatedUserId();

        var trustedFamilyId =
            _requestContext.GetAuthenticatedSessionFamilyId();

        if (trustedUserId != authenticatedUserId ||
            trustedFamilyId != authenticatedSessionFamilyId ||
            authenticatedUserId == Guid.Empty ||
            authenticatedSessionFamilyId == Guid.Empty)
        {
            throw AuthServiceException.AccessDenied();
        }

        await EnforceRateLimitAsync(
            new AuthRateLimitRequest
            {
                Operation =
                    AuthRateLimitOperation.Logout,

                UserId = authenticatedUserId,

                SessionFamilyId =
                    authenticatedSessionFamilyId,

                IpAddressKey =
                    _requestContext.GetRequiredIpAddressKey()
            },
            cancellationToken);
    }
}
