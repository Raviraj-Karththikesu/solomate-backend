namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IPasswordHasher
{
    string HashPassword(string password);

    bool VerifyPassword(
        string password,
        string passwordHash);

    bool NeedsRehash(string passwordHash);
}
