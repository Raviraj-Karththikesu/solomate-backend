using Solo_Mate_backend.DTOs.ServiceProviders;

namespace Solo_Mate_backend.Interfaces.Services.ServiceProviders;

public interface IProviderAccountService
{
    Task<ProviderAccountResponse?> GetOwnAccountAsync(
        Guid authenticatedUserId,
        CancellationToken cancellationToken = default);
}
