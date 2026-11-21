using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Solo_Mate_backend.Services.Authentication;

internal static class AuthRateLimitKeyFactory
{
    public static string CreateDestinationKey(
        string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        var normalizedEmail =
            email.Trim().ToUpperInvariant();

        return CreateHash(normalizedEmail);
    }

    public static string CreateIpAddressKey(
        IPAddress ipAddress)
    {
        ArgumentNullException.ThrowIfNull(ipAddress);

        if (ipAddress.IsIPv4MappedToIPv6)
        {
            ipAddress = ipAddress.MapToIPv4();
        }

        return CreateHash(ipAddress.ToString());
    }

    private static string CreateHash(string value)
    {
        return Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(value)));
    }
}
