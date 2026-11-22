using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Returns safe metadata for an authorized owned listing.
/// </summary>
public sealed class ProviderMediaService
    : IProviderMediaService
{
    private readonly IProviderAccountService _accountService;
    private readonly IProviderMediaRepository _repository;

    public ProviderMediaService(
        IProviderAccountService accountService,
        IProviderMediaRepository repository)
    {
        ArgumentNullException.ThrowIfNull(accountService);
        ArgumentNullException.ThrowIfNull(repository);

        _accountService = accountService;
        _repository = repository;
    }

    public async Task<IReadOnlyList<ListingMediaDto>>
        GetOwnListingMediaAsync(
            Guid authenticatedUserId,
            Guid listingId,
            CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);

        if (listingId == Guid.Empty)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "A valid listing ID is required.");
        }

        var result =
            await _repository.GetOwnedListingMediaAsync(
                authenticatedUserId,
                listingId,
                cancellationToken);

        if (result is null)
        {
            await ProviderServiceAccess.RequireActiveAsync(
                _accountService,
                authenticatedUserId,
                cancellationToken);

            throw new ProviderOperationException(
                ProviderOperationError.NotFound,
                "Listing not found.");
        }

        // An authorized listing with no media returns
        // an empty collection, not a missing-resource error.
        return result;
    }
}
