using Solo_Mate_backend.Interfaces.Services.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Enforces active provider account access before
/// application-level operations.
/// Repositories must independently enforce ownership.
/// </summary>
internal static class ProviderServiceAccess
{
    public static async Task RequireActiveAsync(
        IProviderAccountService accountService,
        Guid authenticatedUserId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (authenticatedUserId == Guid.Empty)
        {
            throw new ProviderOperationException(
                ProviderOperationError.Unauthenticated,
                "An authenticated account is required.");
        }

        var account = await accountService.GetOwnAccountAsync(
            authenticatedUserId,
            cancellationToken);

        if (account is null ||
            account.UserId != authenticatedUserId)
        {
            throw new ProviderOperationException(
                ProviderOperationError.Forbidden,
                "An active service provider account is required.");
        }
    }
}
