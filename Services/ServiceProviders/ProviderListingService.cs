using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
namespace Solo_Mate_backend.Services.ServiceProviders;
/// <summary>
/// Provides authenticated listing reads and validated
/// owner-scoped mutation requests.
///
/// Database authorization, concurrency, effective record
/// validation and policy enforcement remain mandatory
/// within the mutation repository transaction.
/// </summary>
public sealed class ProviderListingService
    : IProviderListingService
{
    private readonly IProviderAccountService _accountService;
    private readonly IProviderListingRepository _repository;
    private readonly IProviderListingMutationRepository
        _mutationRepository;
    public ProviderListingService(
        IProviderAccountService accountService,
        IProviderListingRepository repository,
        IProviderListingMutationRepository mutationRepository)
    {
        ArgumentNullException.ThrowIfNull(accountService);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(mutationRepository);
        _accountService = accountService;
        _repository = repository;
        _mutationRepository = mutationRepository;
    }
    public async Task<ProviderListingPageDto> GetOwnListingsAsync(
        Guid authenticatedUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);
        RequireValidPagination(page, pageSize);
        var result = await _repository.GetOwnedListingsAsync(
            authenticatedUserId,
            page,
            pageSize,
            cancellationToken);
        // A zero-item page can also result from account
        // revocation. Revalidate before returning it.
        if (result.Items.Count == 0)
        {
            await ProviderServiceAccess.RequireActiveAsync(
                _accountService,
                authenticatedUserId,
                cancellationToken);
        }
        return result;
    }
    public async Task<ProviderListingDto?> GetOwnListingAsync(
        Guid authenticatedUserId,
        Guid listingId,
        CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);
        RequireValidListingId(listingId);
        var result = await _repository.GetOwnedListingAsync(
            authenticatedUserId,
            listingId,
            cancellationToken);
        if (result is null)
        {
            await ProviderServiceAccess.RequireActiveAsync(
                _accountService,
                authenticatedUserId,
                cancellationToken);
        }
        return result;
    }
    public async Task<ProviderListingDto> CreateDraftAsync(
        Guid authenticatedUserId,
        CreateProviderListingRequest request,
        CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);
        ArgumentNullException.ThrowIfNull(request);
        RequireValid(
            ProviderInputValidator.ValidateListingCreation(request));
        return await _mutationRepository.CreateOwnedDraftAsync(
            authenticatedUserId,
            request,
            cancellationToken);
    }
    public async Task<ProviderListingDto> UpdateOwnListingAsync(
        Guid authenticatedUserId,
        Guid listingId,
        UpdateProviderListingRequest request,
        CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);
        RequireValidListingId(listingId);
        ArgumentNullException.ThrowIfNull(request);
        RequireValid(
            ProviderInputValidator.ValidateListingUpdate(request));
        return await _mutationRepository.UpdateOwnedAsync(
            authenticatedUserId,
            listingId,
            request,
            cancellationToken);
    }
    public async Task<ProviderListingDto> SubmitOwnListingAsync(
        Guid authenticatedUserId,
        Guid listingId,
        SubmitListingRequest request,
        CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);
        RequireValidListingId(listingId);
        ArgumentNullException.ThrowIfNull(request);
        RequireValid(
            ProviderInputValidator.ValidateListingSubmission(
                request));
        return await _mutationRepository.SubmitOwnedAsync(
            authenticatedUserId,
            listingId,
            request,
            cancellationToken);
    }
    private static void RequireValidListingId(Guid listingId)
    {
        if (listingId == Guid.Empty)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "A valid listing ID is required.");
        }
    }
    private static void RequireValidPagination(
        int page,
        int pageSize)
    {
        if (page < 1)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "Page must be at least one.");
        }
        if (pageSize < 1 || pageSize > 100)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "Page size must be between 1 and 100.");
        }
        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
        {
            throw new ProviderOperationException(
                ProviderOperationError.InvalidInput,
                "Pagination offset exceeds the supported range.");
        }
    }
    private static void RequireValid(
        IReadOnlyList<ValidationResult> errors)
    {
        if (errors.Count == 0)
        {
            return;
        }
        throw new ProviderOperationException(
            ProviderOperationError.InvalidInput,
            string.Join(
                "; ",
                errors.Select(error =>
                    error.ErrorMessage ?? "Invalid field.")));
    }
}
