using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Repositories.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

/// <summary>
/// Proposed module-level registration.
/// Do not activate without centralized integration approval.
/// </summary>
internal static class AuthenticationServiceRegistration
{
    internal static IServiceCollection
        AddAuthenticationRepositoryFoundation(
            this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<
            IAuthUserRepository,
            AuthUserRepository>();

        services.TryAddScoped<
            IVerificationChallengeRepository,
            VerificationChallengeRepository>();

        services.TryAddScoped<
            IPasswordResetTokenRepository,
            PasswordResetTokenRepository>();

        services.TryAddScoped<
            IRefreshSessionRepository,
            RefreshSessionRepository>();

        services.TryAddScoped<
            IExternalIdentityRepository,
            ExternalIdentityRepository>();

        services.TryAddScoped<
            IAuthAuditEventRepository,
            AuthAuditEventRepository>();

        services.TryAddScoped<
            IAuthUnitOfWork,
            AuthUnitOfWork>();

        return services;
    }

    internal static IServiceCollection
        AddAuthenticationSecurityFoundation(
            this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<TimeProvider>(
            TimeProvider.System);

        services.TryAddSingleton<
            IPasswordHasher,
            PasswordHasherService>();

        services.TryAddSingleton<
            ITokenSecurityService,
            TokenSecurityService>();

        services.AddHttpContextAccessor();

        services.TryAddScoped<
            IAuthRequestContext,
            AuthRequestContext>();

        return services;
    }
}
