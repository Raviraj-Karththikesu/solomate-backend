using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

internal static class JwtBearerSecurity
{
    internal static void Configure(JwtBearerOptions options, JwtSettings settings)
    {
        options.MapInboundClaims = false;
        options.SaveToken = false;
        options.IncludeErrorDetails = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = settings.SigningKey,
            ValidateIssuer = true,
            ValidIssuer = settings.Issuer,
            ValidateAudience = true,
            RequireAudience = true,
            ValidAudience = settings.Audience,
            IgnoreTrailingSlashWhenValidatingAudience = false,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = AuthSecurityPolicy.JwtClockSkew,
            NameClaimType = AuthConstants.JwtClaims.Subject,
            RoleClaimType = AuthConstants.JwtClaims.Role
        };
        options.Events = new JwtBearerEvents { OnTokenValidated = ValidateEligibilityAsync };
    }

    private static async Task ValidateEligibilityAsync(TokenValidatedContext context)
    {
        var services = context.HttpContext.RequestServices;
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        Guid userId, familyId;
        UserRole role;
        try
        {
            if (context.SecurityToken is not JsonWebToken token ||
                !TryReadIdentity(token, now, out userId, out familyId, out role))
            {
                context.Fail("Invalid access token.");
                return;
            }
        }
        catch (JsonException)
        {
            context.Fail("Invalid access token.");
            return;
        }

        var repository = services.GetRequiredService<IRefreshSessionRepository>();
        var cancellation = context.HttpContext.RequestAborted;
        try
        {
            if (!await repository.IsBearerEligibleAsync(userId, familyId, role, now.UtcDateTime, cancellation))
            {
                context.Fail("Invalid access token.");
            }
        }
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
            // Deny even when the eligibility store is unavailable. Do not put
            // provider errors or credentials in the authentication result.
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(JwtBearerSecurity))
                .LogError("JWT eligibility lookup failed.");
            context.Fail("Access token validation unavailable.");
        }
    }

    private static bool TryReadIdentity(JsonWebToken token, DateTimeOffset now,
        out Guid userId, out Guid familyId, out UserRole role)
    {
        userId = familyId = default;
        role = default;

        // Inspect the signed payload: a claims principal can already have lost
        // duplicate JSON member names or flattened a single-element array.
        using var document = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(token.EncodedPayload));
        var payload = document.RootElement;
        if (payload.ValueKind != JsonValueKind.Object)
            return false;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in payload.EnumerateObject())
        {
            if (!names.Add(property.Name))
                return false;
        }

        return !names.Contains(ClaimTypes.NameIdentifier) && !names.Contains(ClaimTypes.Role)
            && ReadString(payload, JwtRegisteredClaimNames.Iss) is not null
            && ReadString(payload, JwtRegisteredClaimNames.Aud) is not null
            && ReadId(payload, AuthConstants.JwtClaims.Subject, out userId)
            && ReadId(payload, AuthConstants.JwtClaims.SessionFamilyId, out familyId)
            && ReadId(payload, AuthConstants.JwtClaims.TokenId, out _)
            && AuthConstants.Roles.TryParse(ReadString(payload, AuthConstants.JwtClaims.Role), out role)
            && ReadSeconds(payload, JwtRegisteredClaimNames.Iat, out var issued)
            && ReadSeconds(payload, JwtRegisteredClaimNames.Exp, out var expires)
            && issued >= 0 && issued <= (now + AuthSecurityPolicy.JwtClockSkew).ToUnixTimeSeconds()
            && expires > issued && expires - issued <= (long)AuthSecurityPolicy.AccessTokenLifetime.TotalSeconds;
    }

    private static string? ReadString(JsonElement payload, string name) =>
        payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static bool ReadId(JsonElement payload, string name, out Guid id)
    {
        id = default;
        var text = ReadString(payload, name);
        return text?.Length == 36 && Guid.TryParseExact(text, "D", out id) && id != Guid.Empty;
    }

    private static bool ReadSeconds(JsonElement payload, string name, out long seconds)
    {
        seconds = default;
        return payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out seconds);
    }
}
