using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.IdentityModel.Tokens;

namespace Solo_Mate_backend.Services.Authentication;

internal sealed class JwtSettings
{
    internal string Issuer { get; }
    internal string Audience { get; }
    internal SymmetricSecurityKey SigningKey { get; }

    private JwtSettings(string issuer, string audience, byte[] key)
    {
        Issuer = issuer;
        Audience = audience;
        SigningKey = new SymmetricSecurityKey(key);
    }

    internal static JwtSettings Load(IConfiguration configuration)
    {
        var issuer = RequiredText(configuration, "Jwt:Issuer");
        var audience = RequiredText(configuration, "Jwt:Audience");
        const string keyPath = "Jwt:SigningKey";

        // Use the winning configuration provider. A JSON or command-line
        // override must not silently replace the environment-provided secret.
        var provider = (configuration as IConfigurationRoot)?.Providers
            .Reverse().FirstOrDefault(source => source.TryGet(keyPath, out _));
        if (provider is not EnvironmentVariablesConfigurationProvider ||
            !provider.TryGet(keyPath, out var encoded) || string.IsNullOrWhiteSpace(encoded))
        {
            throw new InvalidOperationException("Supply Jwt:SigningKey through the environment.");
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(encoded);
        }
        catch (FormatException)
        {
            throw InvalidKey();
        }

        if (key.Length < 32 || Convert.ToBase64String(key) != encoded ||
            key.All(value => value == key[0]))
        {
            throw InvalidKey();
        }

        return new JwtSettings(issuer, audience, key);
    }

    private static string RequiredText(IConfiguration configuration, string path)
    {
        var value = configuration[path];
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim() || value.Any(char.IsControl))
        {
            throw new InvalidOperationException($"A valid {path} is required.");
        }

        return value;
    }

    private static InvalidOperationException InvalidKey() =>
        new("Jwt:SigningKey requires a Base64-encoded random key of at least 32 bytes.");
}
