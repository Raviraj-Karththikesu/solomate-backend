using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace Solo_Mate_backend.Services.Notifications.Security;

/// <summary>
/// Push tokens are stored only encrypted (ASP.NET Core Data Protection) plus a
/// SHA-256 lookup hash. Plaintext tokens are never persisted or logged.
/// </summary>
public sealed class DeviceTokenProtector(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector =
        provider.CreateProtector("SoloMate.Notifications.DeviceToken.v1");

    public byte[] Protect(string token) => _protector.Protect(Encoding.UTF8.GetBytes(token));

    public string Unprotect(byte[] protectedToken) => Encoding.UTF8.GetString(_protector.Unprotect(protectedToken));

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>Unique placeholder hash for a superseded registration (TokenHash is unique).</summary>
    public static byte[] Tombstone() => SHA256.HashData(RandomNumberGenerator.GetBytes(32));
}
