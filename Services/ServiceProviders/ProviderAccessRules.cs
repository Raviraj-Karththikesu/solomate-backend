using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.ServiceProviders;

public static class ProviderAccessRules
{
    public static bool IsActiveServiceProvider(User? user)
    {
        return user is not null
            && user.UserId != Guid.Empty
            && user.IsActive
            && user.Role == UserRole.ServiceProvider;
    }

    public static bool CanManageOwnedResource(
        User? authenticatedUser,
        Guid ownerUserId)
    {
        return IsActiveServiceProvider(authenticatedUser)
            && ownerUserId != Guid.Empty
            && authenticatedUser!.UserId == ownerUserId;
    }
}
