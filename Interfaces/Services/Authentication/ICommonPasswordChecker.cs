namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface ICommonPasswordChecker
{
    bool IsCommonPassword(string password);
}
