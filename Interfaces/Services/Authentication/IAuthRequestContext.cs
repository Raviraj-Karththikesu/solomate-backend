namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IAuthRequestContext
{
    string GetRequiredIpAddressKey();

    Guid? GetAuthenticatedUserId();

    Guid? GetAuthenticatedSessionFamilyId();
}
