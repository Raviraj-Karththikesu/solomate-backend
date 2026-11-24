using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Solo_Mate_backend.Services.ConnectMe.Security;

/// <summary>
/// Tamper-resistant cursor protection.
///
/// The signing key must be supplied from approved
/// server-side secret configuration.
///
/// No hard-coded production key, runtime registration
/// or external dependency is introduced.
/// </summary>
public sealed class ConnectMeCursorProtector
{
    private const int FormatVersion = 1;
    private const int MaximumTokenLength = 4096;

    private readonly byte[] _key;

    private sealed record Envelope(
        int Version,
        string Purpose,
        Guid ActorId,
        Guid? ResourceId,
        string Payload);

    public ConnectMeCursorProtector(byte[] signingKey)
    {
        ArgumentNullException.ThrowIfNull(signingKey);

        if (signingKey.Length < 32)
        {
            throw new ArgumentException(
                "A signing key of at least 32 bytes is required.",
                nameof(signingKey));
        }

        _key = signingKey.ToArray();
    }

    private static ValidationException InvalidCursor()
    {
        return new ValidationException(
            "Invalid pagination cursor.");
    }

    private static void ValidateScope(
        string purpose,
        Guid actorId,
        Guid? resourceId)
    {
        if (string.IsNullOrWhiteSpace(purpose) ||
            purpose.Length > 64 ||
            actorId == Guid.Empty ||
            resourceId == Guid.Empty)
        {
            throw InvalidCursor();
        }
    }

    private static string Encode(byte[] value)
    {
        return Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static byte[] Decode(string value)
    {
        if (string.IsNullOrEmpty(value) ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character != '-' &&
                character != '_'))
        {
            throw InvalidCursor();
        }

        string normalized = value
            .Replace('-', '+')
            .Replace('_', '/');

        normalized += new string(
            '=', (4 - normalized.Length % 4) % 4);

        byte[] bytes = Convert.FromBase64String(normalized);

        if (!string.Equals(
                Encode(bytes),
                value,
                StringComparison.Ordinal))
        {
            throw InvalidCursor();
        }

        return bytes;
    }

    public string Protect(
        string purpose,
        Guid actorId,
        Guid? resourceId,
        string payload)
    {
        ValidateScope(purpose, actorId, resourceId);

        if (string.IsNullOrWhiteSpace(payload))
            throw InvalidCursor();

        byte[] data = JsonSerializer.SerializeToUtf8Bytes(
            new Envelope(
                FormatVersion,
                purpose,
                actorId,
                resourceId,
                payload));

        string encoded = Encode(data);

        byte[] signature = HMACSHA256.HashData(
            _key,
            Encoding.ASCII.GetBytes(encoded));

        string token = encoded + "." + Encode(signature);

        if (token.Length > MaximumTokenLength)
            throw InvalidCursor();

        return token;
    }

    public string Unprotect(
        string token,
        string purpose,
        Guid actorId,
        Guid? resourceId)
    {
        ValidateScope(purpose, actorId, resourceId);

        if (string.IsNullOrWhiteSpace(token) ||
            token.Length > MaximumTokenLength)
        {
            throw InvalidCursor();
        }

        try
        {
            string[] parts = token.Split('.');

            if (parts.Length != 2)
                throw InvalidCursor();

            byte[] suppliedSignature = Decode(parts[1]);

            if (suppliedSignature.Length != 32)
                throw InvalidCursor();

            byte[] expectedSignature = HMACSHA256.HashData(
                _key,
                Encoding.ASCII.GetBytes(parts[0]));

            // Authenticate before decoding the payload.
            if (!CryptographicOperations.FixedTimeEquals(
                    suppliedSignature,
                    expectedSignature))
            {
                throw InvalidCursor();
            }

            byte[] data = Decode(parts[0]);

            Envelope? envelope =
                JsonSerializer.Deserialize<Envelope>(data);

            if (envelope is null ||
                envelope.Version != FormatVersion ||
                envelope.ActorId != actorId ||
                envelope.ResourceId != resourceId ||
                !string.Equals(
                    envelope.Purpose,
                    purpose,
                    StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(envelope.Payload))
            {
                throw InvalidCursor();
            }

            return envelope.Payload;
        }
        catch (Exception exception)
            when (exception is FormatException or JsonException)
        {
            throw InvalidCursor();
        }
    }
}
