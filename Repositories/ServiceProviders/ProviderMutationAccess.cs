using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ServiceProviders;
namespace Solo_Mate_backend.Repositories.ServiceProviders;
/// <summary>
/// Provides transaction-scoped authorization and owned
/// resource loading for service-provider mutations.
///
/// Access order: Users, then ProviderProfiles.
///
/// The calling mutation must independently enforce
/// lifecycle, eligibility, concurrency and field policies.
/// </summary>
internal static class ProviderMutationAccess
{
    public static async Task RequireActiveProviderAsync(
        AppDbContext context,
        Guid authenticatedUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        if (authenticatedUserId == Guid.Empty)
        {
            throw new ProviderOperationException(
                ProviderOperationError.Unauthenticated,
                "An authenticated account is required.");
        }
        RequireSerializableTransaction(context);
        var authorized = await context.Users
            .AsNoTracking()
            .AnyAsync(
                user =>
                    user.UserId == authenticatedUserId &&
                    user.IsActive &&
                    user.Role == UserRole.ServiceProvider,
                cancellationToken);
        if (!authorized)
        {
            throw new ProviderOperationException(
                ProviderOperationError.Forbidden,
                "An active service provider account is required.");
        }

        // Check centralized restrictions inside the same
        // Serializable transaction as the provider mutation.
        // Open restrictions deny otherwise active accounts.
        var restricted = await context.AccountRestrictions
            .AsNoTracking()
            .AnyAsync(
                restriction =>
                    restriction.UserId == authenticatedUserId &&
                    restriction.EndedAt == null,
                cancellationToken);
        if (restricted)
        {
            throw new ProviderOperationException(
                ProviderOperationError.Forbidden,
                "An active account restriction prevents this operation.");
        }
    }
    public static async Task<ProviderProfile>
        RequireOwnedProfileAsync(
            AppDbContext context,
            Guid authenticatedUserId,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        // Always verify the active account before
        // accessing the provider-owned resource.
        await RequireActiveProviderAsync(
            context,
            authenticatedUserId,
            cancellationToken);
        var profile = await context.ProviderProfiles
            .AsTracking()
            .SingleOrDefaultAsync(
                item =>
                    item.OwnerUserId == authenticatedUserId,
                cancellationToken);
        if (profile is null)
        {
            throw new ProviderOperationException(
                ProviderOperationError.NotFound,
                "Provider profile not found.");
        }
        return profile;
    }
    private static void RequireSerializableTransaction(
        AppDbContext context)
    {
        var transaction =
            context.Database.CurrentTransaction;
        if (!context.Database.IsSqlServer() ||
            transaction is null ||
            transaction.GetDbTransaction().IsolationLevel !=
                IsolationLevel.Serializable)
        {
            throw new InvalidOperationException(
                "Provider mutation access requires an active Serializable SQL Server transaction.");
        }
    }
}
