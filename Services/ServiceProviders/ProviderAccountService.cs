using Solo_Mate_backend.DTOs.ServiceProviders;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

public sealed class ProviderAccountService
    : IProviderAccountService
{
    private readonly IProviderAccountRepository _repository;

    public ProviderAccountService(
        IProviderAccountRepository repository)
    {
        _repository = repository;
    }

    public async Task<ProviderAccountResponse?> GetOwnAccountAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken = default)
    {
        if (authenticatedUserId == Guid.Empty)
        {
            return null;
        }

        var user = await _repository.GetByUserIdAsync(
            authenticatedUserId,
            cancellationToken);

        if (user is null ||
            !ProviderAccessRules.CanManageOwnedResource(user, authenticatedUserId))
        {
            return null;
        }

        return new ProviderAccountResponse
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            IsEmailVerified = user.IsEmailVerified
        };
    }
}
