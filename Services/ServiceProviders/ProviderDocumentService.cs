using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Returns safe document metadata for the authenticated
/// provider's own business profile.
/// </summary>
public sealed class ProviderDocumentService
    : IProviderDocumentService
{
    private readonly IProviderAccountService _accountService;
    private readonly IProviderDocumentRepository _repository;

    public ProviderDocumentService(
        IProviderAccountService accountService,
        IProviderDocumentRepository repository)
    {
        ArgumentNullException.ThrowIfNull(accountService);
        ArgumentNullException.ThrowIfNull(repository);

        _accountService = accountService;
        _repository = repository;
    }

    public async Task<IReadOnlyList<ProviderDocumentDto>>
        GetOwnDocumentsAsync(
            Guid authenticatedUserId,
            CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);

        var result = await _repository.GetOwnedDocumentsAsync(
            authenticatedUserId,
            cancellationToken);

        if (result is null)
        {
            await ProviderServiceAccess.RequireActiveAsync(
                _accountService,
                authenticatedUserId,
                cancellationToken);

            throw new ProviderOperationException(
                ProviderOperationError.NotFound,
                "Provider profile not found.");
        }

        return result;
    }
}
