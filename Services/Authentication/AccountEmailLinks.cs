using Microsoft.AspNetCore.DataProtection;
using Solo_Mate_backend.DTOs.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class AccountEmailLinks
{
    private readonly Uri _origin;
    private readonly IDataProtectionProvider _protection;

    public AccountEmailLinks(Uri origin, IDataProtectionProvider protection)
    {
        _origin = origin;
        _protection = protection;
    }

    public string Create(bool recovery, Guid challengeId, string code, DateTime expiry)
    {
        var action = recovery ? "recover" : "verify";
        var token = Protector(action).Protect($"{challengeId:D}/{code}", new DateTimeOffset(expiry));
        return new Uri(_origin, $"api/auth/email-link/{action}#{token}").AbsoluteUri;
    }

    public VerifyOtpRequestDto Read(string action, string token)
    {
        var payload = Protector(action).Unprotect(token);
        var fields = payload.Split('/');
        return new VerifyOtpRequestDto { ChallengeId = Guid.Parse(fields[0]), Code = fields[1] };
    }

    private ITimeLimitedDataProtector Protector(string action) =>
        _protection.CreateProtector("SoloMate.AccountEmailLink.v1", action).ToTimeLimitedDataProtector();
}
