using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
namespace Solo_Mate_backend.Services.ServiceProviders;
/// <summary>
/// Provides authenticated, owner-scoped profile operations.
/// Mutation repositories independently revalidate access
/// and mutation policies inside their transaction.
/// </summary>
public sealed class ProviderProfileService
    : IProviderProfileService
{
    private readonly IProviderAccountService _accountService;
    private readonly IProviderProfileRepository _repository;
    private readonly IProviderProfileMutationRepository
        _mutationRepository;
    public ProviderProfileService(
        IProviderAccountService accountService,
        IProviderProfileRepository repository,
        IProviderProfileMutationRepository mutationRepository)
    {
        ArgumentNullException.ThrowIfNull(accountService);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(mutationRepository);
        _accountService = accountService;
        _repository = repository;
        _mutationRepository = mutationRepository;
    }
    public async Task<ProviderProfileDto?> GetOwnProfileAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);
        var result = await _repository
            .GetByOwnerUserIdAsync(
                authenticatedUserId,
                cancellationToken);
        if (result is null)
        {
            // Distinguish missing profile from account
            // revocation during the owner-scoped read.
            await ProviderServiceAccess.RequireActiveAsync(
                _accountService,
                authenticatedUserId,
                cancellationToken);
        }
        return result;
    }
    public async Task<ProviderProfileDto> CreateOwnProfileAsync(
        Guid authenticatedUserId,
        CreateProviderProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);

        ArgumentNullException.ThrowIfNull(request);

        RequireValid(
            ProviderInputValidator
                .ValidateProfileCreation(request));

        return await _mutationRepository.CreateOwnedAsync(
            authenticatedUserId,
            request,
            cancellationToken);
    }

    public async Task<ProviderProfileDto> UpdateOwnProfileAsync(
        Guid authenticatedUserId,
        UpdateProviderProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);
        ArgumentNullException.ThrowIfNull(request);
        RequireValid(
            ProviderInputValidator.ValidateProfileUpdate(request));
        // The repository checks persisted RowVersion,
        // effective values and approved mutation policies.
        // Do not bypass its transaction or policy guard.
        return await _mutationRepository.UpdateOwnedAsync(
            authenticatedUserId,
            request,
            cancellationToken);
    }
    public async Task<ProviderProfileDto> SubmitOwnProfileAsync(
        Guid authenticatedUserId,
        SubmitProviderProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        await ProviderServiceAccess.RequireActiveAsync(
            _accountService,
            authenticatedUserId,
            cancellationToken);
        ArgumentNullException.ThrowIfNull(request);
        RequireValid(
            ProviderInputValidator.ValidateProfileSubmission(
                request));
        return await _mutationRepository.SubmitOwnedAsync(
            authenticatedUserId,
            request,
            cancellationToken);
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
