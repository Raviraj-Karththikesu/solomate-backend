using System.Globalization;
using System.Security.Cryptography;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class PasswordHasherService : IPasswordHasher
{
    private const string Version = "v1";
    private const string Algorithm = "pbkdf2-sha256";

    private const int Iterations = 600_000;
    private const int MaximumSupportedIterations = 5_000_000;

    private const int SaltSize = 16;
    private const int HashSize = 32;

    private const int MinimumPasswordLength = 15;
    private const int MaximumPasswordLength = 128;

    // This hasher is a singleton. Unknown accounts pay the same verification
    // cost as known accounts without generating a fresh hash on every request.
    public string DummyPasswordHash { get; }

    public PasswordHasherService()
    {
        DummyPasswordHash = HashPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    }

    public string HashPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        if (password.Length < MinimumPasswordLength ||
            password.Length > MaximumPasswordLength ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new ArgumentException(
                "Password must contain 15 to 128 characters.",
                nameof(password));
        }

        var salt = RandomNumberGenerator.GetBytes(SaltSize);

        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        try
        {
            return string.Join(
                "$",
                Version,
                Algorithm,
                Iterations.ToString(
                    CultureInfo.InvariantCulture),
                Convert.ToBase64String(salt),
                Convert.ToBase64String(hash));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    public bool VerifyPassword(
        string password,
        string passwordHash)
    {
        if (string.IsNullOrEmpty(password) ||
            password.Length > MaximumPasswordLength)
        {
            return false;
        }

        if (!TryParseHash(
                passwordHash,
                out var iterations,
                out var salt,
                out var expectedHash))
        {
            return false;
        }

        var actualHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        try
        {
            return CryptographicOperations.FixedTimeEquals(
                actualHash,
                expectedHash);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(actualHash);
            CryptographicOperations.ZeroMemory(expectedHash);
        }
    }

    public bool NeedsRehash(string passwordHash)
    {
        if (!TryParseHash(
                passwordHash,
                out var iterations,
                out _,
                out var hash))
        {
            return false;
        }

        CryptographicOperations.ZeroMemory(hash);

        return iterations < Iterations;
    }

    private static bool TryParseHash(
        string? passwordHash,
        out int iterations,
        out byte[] salt,
        out byte[] hash)
    {
        iterations = 0;
        salt = Array.Empty<byte>();
        hash = Array.Empty<byte>();

        if (string.IsNullOrWhiteSpace(passwordHash) ||
            passwordHash.Length > 512)
        {
            return false;
        }

        var parts = passwordHash.Split('$');

        if (parts.Length != 5 ||
            parts[0] != Version ||
            parts[1] != Algorithm)
        {
            return false;
        }

        if (!int.TryParse(
                parts[2],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out iterations))
        {
            return false;
        }

        if (iterations <= 0 ||
            iterations > MaximumSupportedIterations)
        {
            return false;
        }

        try
        {
            salt = Convert.FromBase64String(parts[3]);
            hash = Convert.FromBase64String(parts[4]);

            return salt.Length == SaltSize &&
                   hash.Length == HashSize;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
