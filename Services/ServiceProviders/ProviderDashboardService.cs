using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Returns the authenticated provider's own dashboard.
/// </summary>
public sealed class ProviderDashboardService
    : IProviderDashboardService
{
    private readonly IProviderAccountService _accountService;
    private readonly IProviderDashboardRepository _repository;

    public ProviderDashboardService(
        IProviderAccountService accountService,
        IProviderDashboardRepository repository)
    {
        ArgumentNullException.ThrowIfNull(accountService);
        ArgumentNullException.ThrowIfNull(repository);

        _accountService = accountService;
        _repository = repository;
    }

    public async Task<ProviderDashboardSummaryDto?>
        GetOwnSummaryAsync(
            Guid authenticatedUserId,
            CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);

        var result = await _repository.GetOwnedSummaryAsync(
            authenticatedUserId,
            cancellationToken);

        if (result is null)
        {
            // Recheck account access when the owned resource
            // is no longer available.
            await ProviderServiceAccess.RequireActiveAsync(
                _accountService,
                authenticatedUserId,
                cancellationToken);
        }

        return result;
    }
}
