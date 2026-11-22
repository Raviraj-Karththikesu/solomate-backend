namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface ICompromisedPasswordChecker
{
    Task<CompromisedPasswordStatus> CheckAsync(
        string password,
        CancellationToken cancellationToken = default);
}

public enum CompromisedPasswordStatus
{
    Unknown = 0,
    NotFound = 1,
    Compromised = 2,
    Unavailable = 3
}
